using Application.DataTransferModels.ResponseModel;
using Application.DataTransferModels.UserViewModels;
using Application.Interfaces.User;
using CommonOperations.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PresentationAPI.Controllers.User
{
    [Route("api/user")]
    [ApiController]
    [Authorize]
    public class UserController(IUserService userService) : Controller
    {
        // /api/user 
        [HttpGet]
        public IActionResult GetUser() // Requires a Valid Token
        { // User must be logged in, and can only accesss their own account
            ResponseVM response;

            response = userService.GetUser();

            if (response.StatusCode == ResponseCode.NotFound ||
                response.StatusCode == ResponseCode.Unauthorized ||
                response.StatusCode == ResponseCode.InternalServerError)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Failed to retrieve user data. Please try again later.";
                return BadRequest(response);
            }
            return Ok(response);
        }

        // /api/user/get-profile-image
        [HttpGet("get-profile-image")]
        public IActionResult GetProfileImage() // Requires User ID and Valid Token
        { // User must be logged in, and can only access their own profile image
            ResponseVM response;
            response = userService.GetUserProfileImage();
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            response.StatusCode = ResponseCode.BadRequest;
            response.ErrorMessage = "Failed to retrieve profile image. Please try again later.";
            return Ok(response);
        }

        // /api/user/change-password
        [HttpPost("change-password")]
        public IActionResult ChangePassword(ChangePasswordVM user) // Requires Old Password and New Password
        {
            ResponseVM response = ResponseVM.Instance;
            if (user == null || string.IsNullOrEmpty(user.OldPassword)
                || string.IsNullOrEmpty(user.NewPassword))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Old Password and New Password are required to change the password.";
                return BadRequest(response);
            }
            response = userService.ChangePassword(user);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        // /api/user/save-profile-image
        [HttpPost("save-profile-image")]
        public async Task<IActionResult> SaveProfileImage([FromBody] ProfileImageVM base64Image) // Requires Base64 Image String
        { // User must be logged in, and can only update their own profile image
            ResponseVM response = ResponseVM.Instance;
            if (string.IsNullOrEmpty(base64Image.Base64Image))
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Base64 Image String is required to save profile image.";
                return BadRequest(response);
            }
            response = await userService.SaveUserProfileImage(base64Image.Base64Image);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            return BadRequest(response);
        }

        [HttpPatch("update-user-profile")]
        public async Task<IActionResult> UpdateUserProfile([FromForm] UpdateUserProfileVM userDetails)
        {
            ResponseVM response = ResponseVM.Instance;

            if (userDetails == null)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "Username or Profile Image are required to Update Profile.";
                return BadRequest(response);
            }

            // Convert image to Base64 if present
            string? base64Image = null;
            if (userDetails.Image != null && userDetails.Image.Length > 0)
            {
                using var memoryStream = new MemoryStream();
                await userDetails.Image.CopyToAsync(memoryStream);
                byte[] imageBytes = memoryStream.ToArray();
                base64Image = Convert.ToBase64String(imageBytes);
            }

            response = await userService.UpdateUserProfile(userDetails.Username!, base64Image);

            if (response.StatusCode == ResponseCode.Success)
                return Ok(response);

            return BadRequest(response);
        }

        [HttpPut("update-user")]
        public IActionResult UpdateUser(UpdateUserVM user) // Requires Username/Email/Password
        { // User must be logged in, and can only update their own account details. updates whole user details
            ResponseVM response = ResponseVM.Instance;
            if (user == null)
            {
                response.StatusCode = ResponseCode.BadRequest;
                response.ErrorMessage = "User data is required to update user.";
                return BadRequest("User data is required to update user.");
            }
            response = userService.UpdateUser(user);
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            response.StatusCode = ResponseCode.BadRequest;
            response.ErrorMessage = "Failed to update user. Please ensure all required fields are filled out correctly.";
            return BadRequest(response);
        }

        // /api/user/delete-account
        [HttpDelete("delete-account")]
        public IActionResult DeleteAccount() // Requires Valid Token
        { // User must be logged in, and can only delete his own account
            ResponseVM response = userService.DeleteUser();
            if (response.StatusCode == ResponseCode.Success)
            {
                return Ok(response);
            }
            response.StatusCode = ResponseCode.BadRequest;
            response.ErrorMessage = "Failed to delete account. Please try again later.";
            return BadRequest(response);
        }
    }
}
