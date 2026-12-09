
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ZedcartCore.Models
{
    public class Order
    {
        [Key]
        public int OrderId { get; set; }


        // Customer Information

        [Required]
        public string UserId { get; set; } = string.Empty;

        public ApplicationUser User { get; set; } = null!;


        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;


        [Required]
        [StringLength(10)]
        public string PhoneNumber { get; set; } = string.Empty;


        // Delivery Address

        [Required]
        [StringLength(150)]
        public string HouseName { get; set; } = string.Empty;


        [Required]
        [StringLength(200)]
        public string Street { get; set; } = string.Empty;


        [StringLength(150)]
        public string? Landmark { get; set; }


        [Required]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;


        [Required]
        [StringLength(100)]
        public string District { get; set; } = string.Empty;


        [Required]
        [StringLength(100)]
        public string State { get; set; } = string.Empty;


        [Required]
        [StringLength(6)]
        public string Pincode { get; set; } = string.Empty;


        // Order Amount

        [Precision(18, 2)]
        public decimal TotalAmount { get; set; }


        // Payment Information

        [Required]
        [StringLength(30)]
        public string PaymentMethod { get; set; } = "COD";


        [Required]
        [StringLength(30)]
        public string PaymentStatus { get; set; } = "Pending";


        // Order Information

        [Required]
        [StringLength(30)]
        public string OrderStatus { get; set; } = "Placed";


        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public ICollection<OrderItem> OrderItems { get; set; }
    = new List<OrderItem>();
    }
}
