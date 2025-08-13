using Application.DataTransferModels.ResponseModel;
using Application.DataTransferModels.TokenVM;
using Application.DataTransferModels.UserViewModels;
using Application.Interfaces.Auth;
using Application.Mappers;
using CommonOperations.Constants;
using CommonOperations.Encryption;
using CommonOperations.Methods;
using Dapper;
using Domain.Models.Entities.OTP;
using Domain.Models.Entities.Token;
using Infrastructure.Context;
using Infrastructure.Services.Token;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using MimeKit;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using static System.Net.WebRequestMethods;

namespace Infrastructure.Services.Auth
{
    public class AuthService(AppDBContext appDBContext, TokenService tokenService, IConfiguration config) : IAuthService
    {
        public ResponseVM SignUp(RegisterUserVM user)
        {
            ResponseVM response = ResponseVM.Instance;

            if (!string.IsNullOrWhiteSpace(user.Username)
                && !string.IsNullOrWhiteSpace(user.Email)
                && !string.IsNullOrWhiteSpace(user.Password))
            {
                var existingUser = appDBContext.Users.FirstOrDefault(u => u.Email == user.Email);
                if (existingUser != null)
                {
                    response.StatusCode = ResponseCode.Conflict;
                    response.ErrorMessage = "Error Signing Up! Email already in use.";
                    return response;
                }

                if (!Methods.IsValidEmailFormat(user.Email))
                {
                    response.StatusCode = ResponseCode.BadRequest;
                    response.ErrorMessage = "Invalid Email Format";
                    return response;
                }

                response = SendOTP(user.Email);
                long OTP = response.Data;
                if (response.StatusCode != ResponseCode.Success)
                {
                    response.StatusCode = ResponseCode.BadRequest;
                    response.ErrorMessage = "Failed to send OTP. Please try again.";
                    return response;
                }

                try
                {
                    Domain.Models.Entities.Users.User userToSave = user.ToDomainModel();

                    userToSave.Password = Encryption.EncryptPassword(user.Password, config);
                    var result = appDBContext.Users.Add(userToSave);
                    appDBContext.SaveChanges();
                    response.StatusCode = ResponseCode.Success;
                    response.ResponseMessage = "User Created Successfully";
                    response.Data = new
                    {
                        result.Entity.UserID
                    };

                    UserOTP userOTP = new UserOTP
                    {
                        OTPID = Guid.NewGuid(),
                        UserID = result.Entity.UserID,
                        OTP = OTP,
                        Expiry = DateTime.UtcNow.AddMinutes(Convert.ToDouble(config["OTPExpiryMinutes"]))
                    };
                    appDBContext.UserOTPs.Add(userOTP);
                    appDBContext.SaveChanges();
                }
                catch (Exception ex)
                {
                    response.StatusCode = ResponseCode.BadRequest;
                    response.ErrorMessage = "Failed to Create User: " + ex.Message;
                }
            }
            else
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Error Signing Up! Username, Email and Password are required!";
            }
            return response;
        }

        public ResponseVM SignIn(LoginUserVM user)
        {
            ResponseVM response = ResponseVM.Instance;

            if (!string.IsNullOrWhiteSpace(user.Email) && !string.IsNullOrWhiteSpace(user.Password))
            {
                try
                {
                    var parameters = new DynamicParameters();
                    parameters.Add("@Email", user.Email);
                    parameters.Add("@Password", Encryption.EncryptPassword(user.Password, config));
                    var users = Methods.ExecuteStoredProceduresList("SP_GetUser", parameters);

                    if (users == null || !users.Result.Any())
                    {
                        response.StatusCode = ResponseCode.Unauthorized;
                        response.ErrorMessage = "Invalid Credentials.";
                        return response;
                    }
                    dynamic firstUser = users.Result.First();
                    var userJson = JsonSerializer.Serialize(firstUser);
                    var userEntity = JsonSerializer.Deserialize<Domain.Models.Entities.Users.User>(userJson)!;

                    if (firstUser.IsDeleted)
                    {
                        response.StatusCode = ResponseCode.Success;
                        response.ErrorMessage = "User account is deleted.";
                        response.Data = new
                        {
                            isDeleted = userEntity.IsDeleted
                        };
                        return response;
                    }

                    if (!firstUser.IsActive)
                    {
                        response = SendOTP(user.Email, "Welcome To AuthApp");

                        Guid userID = userEntity.UserID;
                        var userOtp = appDBContext.UserOTPs.FirstOrDefault( a => a.UserID == userID);
                        userOtp!.OTP = response.Data;
                        userOtp.Expiry = DateTime.UtcNow.AddMinutes(Convert.ToDouble(config["OTPExpiryMinutes"]));

                        appDBContext.UserOTPs.Update(userOtp);
                        appDBContext.SaveChanges();

                        response.StatusCode = ResponseCode.Success;
                        response.ErrorMessage = "User account is not active. Please verify your email. OTP sent to email!";
                        response.Data = new
                        {
                            isActive = userEntity.IsActive
                        };
                        return response;
                    }

                    response.StatusCode = ResponseCode.Success;
                    response.ResponseMessage = "Login Successful";
                    AuthResult tokens = GenerateTokens(userEntity);
                    UserDTO userDTO = UserMapper.MapToDTO(users.Result);
                    response.Data = UserMapper.FlattenUserWithToken(userDTO, tokens.AccessToken, tokens.RefreshToken);
                }
                catch (Exception ex)
                {
                    response.StatusCode = ResponseCode.BadRequest;
                    response.ErrorMessage = "Error Signing In!: " + ex.Message;
                }
            }
            else
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Error Signing In! Email and Password are required!";
            }

            return response;
        }

        public ResponseVM SignOut()
        {
            ResponseVM response = ResponseVM.Instance;
            string email = tokenService.Email;
            Domain.Models.Entities.Users.User user = appDBContext.Users.FirstOrDefault(u => u.Email == email)!;
            if (user == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User not found.";
                return response;
            }

            var refreshToken = appDBContext.RefreshTokens
                .Where(r => r.UserID == user.UserID)
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault();

            if(refreshToken == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "No active refresh token found.";
                return response;
            }

            var token = appDBContext.RefreshTokens.FirstOrDefault(x => x.Token == refreshToken.Token);
            if (token == null)
            {
                response.StatusCode = ResponseCode.Unauthorized;
                response.ErrorMessage = "Invalid refresh token.";
                return response;
            }
            token.IsRevoked = true;
            appDBContext.SaveChanges();
            response.StatusCode = ResponseCode.Success;
            response.ResponseMessage = "Logged out successfully.";
            return response;
        }

        public AuthResult GenerateTokens(Domain.Models.Entities.Users.User user)
        {
            var accessToken = GenerateJWT(user);

            var refreshToken = new RefreshToken
            {
                Token = Guid.NewGuid().ToString(),
                UserID = user.UserID,
                ExpiresAt = DateTime.UtcNow.AddDays(Convert.ToDouble(config["JWT:RefreshTokenExpiryDays"]))
            };

            appDBContext.RefreshTokens.Add(refreshToken);
            appDBContext.SaveChanges();

            return new AuthResult
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken.Token
            };
        }

        public string GenerateJWT(Domain.Models.Entities.Users.User user)
        {
            var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JWT:Secret"]!));
            var encryptionKey = new SymmetricSecurityKey(Convert.FromBase64String(config["JWT:EncryptionKey"]!));
            _ = Convert.FromBase64String(config["JWT:EncryptionKey"]!);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.UserID.ToString()),
                new(ClaimTypes.Email, user.Email),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Issuer = config["JWT:ValidIssuer"],
                Audience = config["JWT:ValidAudience"],
                Expires = DateTime.UtcNow.AddMinutes(Convert.ToDouble(config["JWT:AccessTokenExpiryMinutes"])),
                SigningCredentials = new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256),

                EncryptingCredentials = new EncryptingCredentials(
                    encryptionKey,
                    SecurityAlgorithms.Aes256KW,
                    SecurityAlgorithms.Aes256CbcHmacSha512)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var securityToken = tokenHandler.CreateToken(tokenDescriptor);

            return tokenHandler.WriteToken(securityToken);
        }

        public ResponseVM SendOTP(string email, string? subject = "Welcome To AuthApp")
        {
            ResponseVM response = ResponseVM.Instance;
            long OTP = Methods.GenerateOTP();
            string template = $"Your OTP to register account is: {OTP}";

            if (subject == "Resend OTP for AuthApp")
                template = $"Your OTP to verify account is: {OTP}";
            else if (subject == "Reset OTP for AuthApp account")
                template = $"Your OTP to reset your account is: {OTP}";

            string emailSubject = subject!;
            string emailBody = template;

            try
            {
                SendEmail(email, emailSubject, emailBody);
                response.StatusCode = ResponseCode.Success;
                response.Data = OTP;
            }
            catch (Exception ex)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ResponseMessage = "Failed to send email: " + ex.Message;
            }
            return response;
        }

        public ResponseVM ResendOTP(string email, string? operation)
        {
            ResponseVM response = ResponseVM.Instance;
            var normalizedEmail = email.Trim().ToLowerInvariant();
            var user = appDBContext.Users.FirstOrDefault(u => u.Email == normalizedEmail);

            if (user == null)
            {
                response.ErrorMessage = "User not found.";
                response.StatusCode = ResponseCode.NotFound;
                return response;
            }
            if (user.IsActive && operation != "forgot-password")
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "User is already active. No need to resend OTP.";
                return response;
            }

            string subject = operation == "forgot-password" ? "Reset OTP for AuthApp account" : "Resend OTP for AuthApp";
            var otpResponse = SendOTP(email, subject);

            if (otpResponse.StatusCode != ResponseCode.Success)
                return otpResponse;

            if (otpResponse.Data is not long otp)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Invalid OTP value returned.";
                return response;
            }

            UserOTP userOTP = appDBContext.UserOTPs.FirstOrDefault(u => u.UserID == user.UserID)!;
            if (userOTP == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User OTP not found.";
                return response;
            }

            userOTP.OTP = otp;
            userOTP.Expiry = DateTime.UtcNow.AddMinutes(Convert.ToDouble(config["OTPExpiryMinutes"]));
            appDBContext.UserOTPs.Update(userOTP);

            try
            {
                appDBContext.SaveChanges();
                response.StatusCode = ResponseCode.Success;
                response.ResponseMessage = operation == "forgot-password"
                                                    ? "OTP to reset account sent successfully"
                                                    : "OTP resent successfully.";
                return response;
            }
            catch
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Failed to update user OTP.";
                return response;
            }
        }

        public ResponseVM VerifyOTP(string email, long otp)
        {
            ResponseVM response = ResponseVM.Instance;
            var user = appDBContext.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User not found.";
                return response;
            }
            UserOTP userOTP = appDBContext.UserOTPs.FirstOrDefault(u => u.UserID == user.UserID)!;
            if (userOTP == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User OTP not found.";
                return response;
            }

            if (userOTP.Expiry < DateTime.UtcNow)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "OTP has expired. Please request a new OTP.";
                userOTP.Expiry = DateTime.MinValue;
                userOTP.OTP = 0L;
                appDBContext.UserOTPs.Update(userOTP);
                appDBContext.SaveChanges();
                return response;
            }
            else if (userOTP.OTP == otp && userOTP.Expiry > DateTime.UtcNow)
            {
                if (!user.IsActive) user.IsActive = true;

                userOTP.Expiry = DateTime.MinValue;
                userOTP.OTP = 0L;
                appDBContext.UserOTPs.Update(userOTP);

                appDBContext.SaveChanges();
                response.StatusCode = ResponseCode.Success;
                response.ResponseMessage = "OTP verified successfully.";
                response.Data = new
                {
                    UserId = user.UserID
                };
            }
            else
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Invalid OTP.";
            }
            return response;
        }

        public ResponseVM SendEmail(string toEmail, string subject, string body)
        {
            string smtpServer = config["SmtpSettings:Server"]!;
            int smtpPort = Convert.ToInt32(config["SmtpSettings:Port"])!;
            string smtpUsername = config["SmtpSettings:Username"]!;
            string smtpPassword = config["SmtpSettings:Password"]!;

            ResponseVM response = ResponseVM.Instance;

            using (var smtpClient = new MailKit.Net.Smtp.SmtpClient())
            {
                smtpClient.ServerCertificateValidationCallback = (s, c, h, e) => true;

                smtpClient.Connect(smtpServer, smtpPort, SecureSocketOptions.SslOnConnect);

                smtpClient.Authenticate(smtpUsername, smtpPassword);

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("AuthApp", smtpUsername));
                message.To.Add(new MailboxAddress("Recipient", toEmail));
                message.Subject = subject;

                message.Body = new TextPart("plain")
                {
                    Text = body
                };

                smtpClient.Send(message);
                smtpClient.Disconnect(true);
            }
            return response;
        }

        public ResponseVM ResetPassword(string email, string newPassword, long otp)
        {
            ResponseVM response = ResponseVM.Instance;
            var user = appDBContext.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User not found.";
                return response;
            }
            var userOTP = appDBContext.UserOTPs.FirstOrDefault(u => u.UserID == user.UserID);
            if (userOTP == null || userOTP.OTP != otp)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "OTP incorrect.";
                return response;
            }

            userOTP!.OTP = 0;
            userOTP.Expiry = DateTime.MinValue;

            user.Password = Encryption.EncryptPassword(newPassword, config);
            try
            {
                appDBContext.SaveChanges();
                response.StatusCode = ResponseCode.Success;
                response.ResponseMessage = "Password reset successfully.";
            }
            catch (Exception ex)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Failed to reset password: " + ex.Message;
            }
            return response;
        }

        public ResponseVM RefreshToken(TokenRequestVM refreshTokenRequest)
        {
            ResponseVM response = ResponseVM.Instance;
            var refreshToken = appDBContext.RefreshTokens
                .FirstOrDefault(r => r.Token == refreshTokenRequest.RefreshToken);
            if (refreshToken == null || refreshToken.IsRevoked || refreshToken.ExpiresAt < DateTime.UtcNow)
            {
                response.StatusCode = ResponseCode.Unauthorized;
                response.ErrorMessage = "Invalid or expired refresh token.";
                return response;
            }
            var user = appDBContext.Users.Find(refreshToken.UserID);
            if (user == null)
            {
                response.StatusCode = ResponseCode.NotFound;
                response.ErrorMessage = "User not found.";
                return response;
            }
            var newAccessToken = GenerateJWT(user);
            refreshToken.Token = Guid.NewGuid().ToString();
            refreshToken.ExpiresAt = DateTime.UtcNow.AddDays(Convert.ToDouble(config["JWT:RefreshTokenExpiryDays"]));

            appDBContext.SaveChanges();
            response.StatusCode = ResponseCode.Success;
            response.ResponseMessage = "Tokens refreshed successfully.";
            response.Data = new AuthResult
            {
                AccessToken = newAccessToken,
                RefreshToken = refreshToken.Token
            };
            return response;
        }

        public async Task<object> SignInOrSignUpGoogleAsync(string email, string name, string googleId, bool emailVerified, string idToken, string googleRefreshToken, string googleAccessToken)
        {
            var user = await appDBContext.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null)
            {
                user = new Domain.Models.Entities.Users.User
                {
                    UserID = Guid.NewGuid(),
                    Email = email,
                    Username = name ?? email.Split('@')[0],
                    IsActive = emailVerified,
                    IsDeleted = false,
                    Password = ""
                };

                appDBContext.Users.Add(user);
                await appDBContext.SaveChangesAsync();
            }
            else
            {
                if (!user.IsActive && emailVerified) // activate user if it was inactive
                {
                    user.IsActive = true;
                    appDBContext.Users.Update(user);
                    await appDBContext.SaveChangesAsync();
                }
            }

            var jwt = GenerateTokens(user);

            return new
            {
                success = true,
                user.UserID,
                user.Email,
                user.Username,
                user.IsActive,
                user.IsDeleted,
                user.ProfileImage,
                jwt.AccessToken,
                jwt.RefreshToken
            };
        }
    }
}
