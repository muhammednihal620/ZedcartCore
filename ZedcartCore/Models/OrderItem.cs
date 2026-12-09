
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ZedcartCore.Models
{
    public class OrderItem
    {
        [Key]
        public int OrderItemId { get; set; }


        // Order Relationship

        [Required]
        public int OrderId { get; set; }

        public Order Order { get; set; } = null!;


        // Product Information

        public int? ProductId { get; set; }

        public Product? Product { get; set; }


        [Required]
        [StringLength(150)]
        public string ProductName { get; set; } = string.Empty;


        public string? ImageUrl { get; set; }


        // Product Price at Purchase Time

        [Precision(18, 2)]
        public decimal Price { get; set; }


        // Purchased Quantity

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }


        // Product Subtotal

        [Precision(18, 2)]
        public decimal Subtotal { get; set; }
    }
}
