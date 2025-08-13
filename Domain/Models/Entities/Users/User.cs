using System.ComponentModel.DataAnnotations;

namespace Domain.Models.Entities.Users
{
    public class User
    {
        [Key]
        public Guid UserID { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool IsActive { get; set; } = false;
        public bool IsDeleted { get; set; } = false;
        public string ProfileImage { get; set; } = "";
        public string ImageKey { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
    }
}
