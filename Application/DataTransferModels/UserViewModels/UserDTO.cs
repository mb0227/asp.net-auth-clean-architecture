namespace Application.DataTransferModels.UserViewModels
{
    public class UserDTO
    {
        public Guid? UserID { get; set; }
        public string? Username { get; set; } = string.Empty;
        public string? Email { get; set; } = string.Empty;
        public bool? IsActive { get; set; }
        public bool? IsDeleted { get; set; }
        public string? ProfileImage { get; set; } = string.Empty;
    }
}
