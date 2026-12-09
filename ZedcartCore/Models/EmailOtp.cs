using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ZedcartCore.Models
{
    [Index(nameof(UserId), nameof(Purpose))]
    public class EmailOtp
    {
        [Key]
        public int EmailOtpId { get; set; }

        [Required]
        [StringLength(450)]
        public string UserId { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(64)]
        public string OtpHash { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Purpose { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;

        public DateTime ExpiresAt { get; set; }

        public int FailedAttempts { get; set; } = 0;

        public bool IsUsed { get; set; } = false;

        public DateTime? UsedAt { get; set; }

        public bool IsRevoked { get; set; } = false;

        [Timestamp]
        public byte[] RowVersion { get; set; }
            = Array.Empty<byte>();
    }
}