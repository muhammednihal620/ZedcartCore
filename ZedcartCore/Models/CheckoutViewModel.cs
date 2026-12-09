
using System.ComponentModel.DataAnnotations;

namespace ZedcartCore.Models
{
    public class CheckoutViewModel
    {
        [Required(ErrorMessage = "Full name is required")]
        [StringLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;


        [Required(ErrorMessage = "Mobile number is required")]
        [RegularExpression(@"^[0-9]{10}$",
            ErrorMessage = "Enter a valid 10-digit mobile number")]
        [Display(Name = "Mobile Number")]
        public string PhoneNumber { get; set; } = string.Empty;


        [Required(ErrorMessage = "House name is required")]
        [StringLength(150)]
        [Display(Name = "House Name / Building Number")]
        public string HouseName { get; set; } = string.Empty;


        [Required(ErrorMessage = "Street or area is required")]
        [StringLength(200)]
        [Display(Name = "Street / Area")]
        public string Street { get; set; } = string.Empty;


        [StringLength(150)]
        public string? Landmark { get; set; }


        [Required(ErrorMessage = "City is required")]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;


        [Required(ErrorMessage = "District is required")]
        [StringLength(100)]
        public string District { get; set; } = string.Empty;


        [Required(ErrorMessage = "State is required")]
        [StringLength(100)]
        public string State { get; set; } = string.Empty;


        [Required(ErrorMessage = "Pincode is required")]
        [RegularExpression(@"^[1-9][0-9]{5}$",
            ErrorMessage = "Enter a valid 6-digit pincode")]
        public string Pincode { get; set; } = string.Empty;


        [Required(ErrorMessage = "Select a payment method")]
        [RegularExpression("^COD$",
            ErrorMessage = "Only Cash on Delivery is available")]
        [Display(Name = "Payment Method")]
        public string PaymentMethod { get; set; } = "COD";


        // ==============================
        // BUY NOW PROPERTIES
        // ==============================

        public bool IsBuyNow { get; set; } = false;


        [Range(1, int.MaxValue,
            ErrorMessage = "Invalid product")]
        public int? ProductId { get; set; }


        [Range(1, int.MaxValue,
            ErrorMessage = "Invalid quantity")]
        public int Quantity { get; set; } = 1;
    }
}
