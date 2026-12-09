using System.ComponentModel.DataAnnotations;

namespace ZedcartCore.Models
{
    public class AdminVerifyOtpViewModel
    {
        // Admin Email
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        [StringLength(256)]
        [Display(Name = "Admin Email")]
        public string Email { get; set; } = string.Empty;

        // Admin Login OTP
        [Required(ErrorMessage = "Please enter your OTP.")]

        [StringLength(
            6,
            MinimumLength = 6,
            ErrorMessage = "OTP must contain 6 digits.")]

        [RegularExpression(
            @"^[0-9]{6}$",
            ErrorMessage = "OTP must contain only numbers.")]

        [Display(Name = "Admin Verification Code")]
        public string Otp { get; set; } = string.Empty;
    }
}