using System.ComponentModel.DataAnnotations;

namespace Domain.Models.Entities.OTP
{
    public class UserOTP
    {
        [Key]
        public Guid OTPID { get; set; } = Guid.NewGuid();
        public long OTP { get; set; }
        public DateTime Expiry { get; set; }
        public Guid UserID { get; set; } = Guid.Empty;
    }
}
