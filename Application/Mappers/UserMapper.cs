using Application.DataTransferModels.UserViewModels;
using Domain.Models.Entities.Users;

namespace Application.Mappers
{
    public static class UserMapper
    {
        public static User ToDomainModel(this RegisterUserVM vm)
        {
            return new User
            {
                Username = vm.Username,
                Email = vm.Email,
                Password = vm.Password,
            };
        }

        public static UserDTO ToUserDTO(this User user)
        {
            return new UserDTO
            {
                UserID = user.UserID,
                Username = user.Username,
                Email = user.Email,
                IsActive = user.IsActive,
                IsDeleted = user.IsDeleted,
                ProfileImage = user.ProfileImage ?? string.Empty
            };
        }

        public static User ToUser(this UserDTO user)
        {
            return new User
            {
                UserID = (Guid)user.UserID!,
                Username = user.Username!,
                Email = user.Email!,
                IsActive = (bool)user.IsActive!,
                IsDeleted = (bool)user.IsDeleted!,
                ProfileImage = user.ProfileImage ?? string.Empty
            };
        }

        public static UserDTO MapToDTO(IEnumerable<dynamic> records)
        {
            var first = records.First();
            var dto = new UserDTO
            {
                UserID = first.UserID,
                Username = first.Username,
                Email = first.Email,
                IsActive = first.IsActive,
                IsDeleted = first.IsDeleted,
                ProfileImage = first.ProfileImage
            };
            return dto;
        }

        public static object FlattenUserWithToken(UserDTO dto, string accessToken, string refreshToken)
        {
            return new
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                dto.UserID,
                dto.Username,
                dto.Email,
                dto.IsActive,
                dto.IsDeleted,
                dto.ProfileImage
            };
        }
    }
}
