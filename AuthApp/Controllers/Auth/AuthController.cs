using Application.DataTransferModels.ResponseModel;
using Application.DataTransferModels.TokenVM;
using Application.DataTransferModels.UserViewModels;
using Application.Interfaces.Auth;
using CommonOperations.Constants;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace PresentationAPI.Controllers.Auth
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController(IAuthService authService, IConfiguration config) : Controller
    {
        private readonly HttpClient HttpClient = new HttpClient();

        // /api/auth/signup
        [HttpPost("signup")]
        public IActionResult SignUp(RegisterUserVM user) // Requires Username, Email, Password
        { // user can sign up with username, email, and password
            ResponseVM response = ResponseVM.Instance;
            if (user == null)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "User data is required";
                return BadRequest(response);
            }
            response = authService.SignUp(user);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // api/user/signin
        [HttpPost("signin")]
        public IActionResult SignIn(LoginUserVM user) // Requires Email, Password
        { // user can sign in with email and password
            ResponseVM response = ResponseVM.Instance;
            if (user == null)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "User data is required";
                return BadRequest(response);
            }
            response = authService.SignIn(user);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/auth/signout
        [HttpPost("signout")]
        [Authorize]
        public IActionResult Logout() // Requires Refresh Token
        { // user can sign out by providing their refresh token, which will invalidate the token
            ResponseVM response = ResponseVM.Instance;
            response = authService.SignOut();
            if (response.StatusCode == ResponseCode.Success)
            {
                response.ResponseMessage = "Successfully signed out.";
                response.StatusCode = ResponseCode.Success;
                return Ok(response);
            }
            response.StatusCode = ResponseCode.BadRequest;
            response.ErrorMessage = "Failed to sign out. Please try again later.";
            return BadRequest(response);
        }

        // /api/auth/verify-otp
        [HttpPost("verify-otp")]
        public IActionResult VerifyOTP([FromBody] VerifyOTPVM model) // Requires Email and OTP
        { // after correctly signing up, user needs to verify their email with OTP. by default, users status IsActive is false
            ResponseVM response = ResponseVM.Instance;
            if (string.IsNullOrEmpty(model.Email))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Email is required to verify OTP.";
                return BadRequest(response);
            }
            response = authService.VerifyOTP(model.Email, model.OTP);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/auth/resend-otp
        [HttpPost("resend-otp")]
        public IActionResult ResendOTP([FromBody] EmailVM model) // Requires Email to resend OTP
        { // user can resend OTP to their email if they didn't receive it during signup
            ResponseVM response = ResponseVM.Instance;
            if (string.IsNullOrEmpty(model.Email))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Email is required to resend OTP.";
                return BadRequest(response);
            }
            response = authService.ResendOTP(model.Email);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/auth/forgot-password
        [HttpPost("forgot-password")]
        public IActionResult ForgotPassword([FromBody] EmailVM model) // Requires Email to send OTP for password reset
        { // user can reset their password by providing their email, which will send an OTP to that email
            ResponseVM response = ResponseVM.Instance;
            if (string.IsNullOrEmpty(model.Email))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Email is required to reset the password.";
                return BadRequest(response);
            }
            response = authService.ResendOTP(model.Email, "forgot-password");
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/auth/reset-password
        [HttpPost("reset-password")]
        public IActionResult ResetPassword(ResetPasswordVM user) // Requires Email, Password and OTP
        { // After forgot-password, reset-password api will be called. Which will reset the user's password
            ResponseVM response = ResponseVM.Instance;
            if (user == null || string.IsNullOrEmpty(user.Email) || string.IsNullOrEmpty(user.Password))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Email, OTP, and New Password are required to reset the password.";
                return BadRequest(response);
            }
            response = authService.ResetPassword(user.Email, user.Password, user.OTP);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/auth/refresh
        [HttpPost("refresh")]
        public IActionResult Refresh(TokenRequestVM request) // Requires Refresh Token to generate new access token
        { // user can refresh their access token by providing their refresh token
            ResponseVM response = ResponseVM.Instance;
            if (request == null || string.IsNullOrEmpty(request.RefreshToken))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Refresh token is required.";
                return BadRequest(response);
            }
            response = authService.RefreshToken(request);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        [HttpGet("google/login")]
        public IActionResult Login()
        {
            ResponseVM response = ResponseVM.Instance;
            var clientId = config["GoogleAuth:ClientId"];
            var redirectUri = config["GoogleAuth:RedirectUri"];
            var scope = "openid email profile";
            var state = Guid.NewGuid().ToString("N");

            var url =
                $"https://accounts.google.com/o/oauth2/v2/auth" +
                $"?client_id={clientId}" +
                $"&response_type=code" +
                $"&scope={Uri.EscapeDataString(scope)}" +
                $"&redirect_uri={Uri.EscapeDataString(redirectUri!)}" +
                $"&access_type=offline" +     // requests refresh token
                $"&prompt=consent" +          // forces refresh token issuance; remove if not needed
                $"&state={state}";

            response.StatusCode = ResponseCode.Success;
            response.Data = new { url };
            return Ok(response);
        }

        [HttpPost("google/callback")]
        public async Task<IActionResult> Callback([FromQuery] string code, [FromQuery] string state)
        {
            ResponseVM response = ResponseVM.Instance;
            if (string.IsNullOrWhiteSpace(code))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Authorization code is required.";
                return BadRequest(response);
            }

            var clientId = config["GoogleAuth:ClientId"]!;
            var clientSecret = config["GoogleAuth:ClientSecret"]!;
            var redirectUri = config["GoogleAuth:RedirectUri"]!;

            var tokenRequest = new Dictionary<string, string>()
            {
                {"code", code},
                {"client_id", clientId},
                {"client_secret", clientSecret},
                {"redirect_uri", redirectUri},
                {"grant_type", "authorization_code"}
            };

            var tokenResponse = await HttpClient.PostAsync("https://oauth2.googleapis.com/token",
                new FormUrlEncodedContent(tokenRequest));

            if (!tokenResponse.IsSuccessStatusCode)
            {
                var err = await tokenResponse.Content.ReadAsStringAsync();
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Token exchange failed.";
                return BadRequest(response);
            }

            var tokenJson = await tokenResponse.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(tokenJson);
            var root = doc.RootElement;

            var idToken = root.GetProperty("id_token").GetString();
            var googleAccessToken = root.GetProperty("access_token").GetString();
            var googleRefreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;

            GoogleJsonWebSignature.Payload payload;
            try
            {
                payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings()
                {
                    Audience = [clientId]
                });
            }
            catch
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Invalid ID token.";
                return BadRequest(response);
            }

            var email = payload.Email;
            var name = payload.Name;
            var googleId = payload.Subject;
            var emailVerified = payload.EmailVerified;

            var authResult = await authService.SignInOrSignUpGoogleAsync(
                email, name, googleId, emailVerified, idToken!, googleRefreshToken!, googleAccessToken!
            );

            return Ok(authResult);
        }
    }
}
