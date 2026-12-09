using System.ComponentModel.DataAnnotations;

namespace ZedcartCore.Models
{
    public class VerifyOtpViewModel
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        [StringLength(256)]
        [Display(Name = "Email Address")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your OTP.")]
        [StringLength(
            6,
            MinimumLength = 6,
            ErrorMessage = "OTP must contain 6 digits.")]
        [RegularExpression(
            @"^[0-9]{6}$",
            ErrorMessage = "OTP must contain only numbers.")]
        [Display(Name = "Verification Code")]
        public string Otp { get; set; } = string.Empty;
    }
}