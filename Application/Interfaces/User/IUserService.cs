using Application.DataTransferModels.ResponseModel;
using Application.DataTransferModels.UserViewModels;

namespace Application.Interfaces.User
{
    public interface IUserService
    {
        ResponseVM GetUser();
        ResponseVM ChangePassword(ChangePasswordVM user);
        ResponseVM DeleteUser();
        ResponseVM UpdateUser(UpdateUserVM user);
        ResponseVM GetUserProfileImage();
        Task<ResponseVM> SaveUserProfileImage(string base64Image);
        Task<ResponseVM> UpdateUserProfile(string username, string? base64Image);
    }
}
