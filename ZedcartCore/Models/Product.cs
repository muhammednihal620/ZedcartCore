
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZedcartCore.Models
{
    public class Product
    {
        public int ProductId { get; set; }


        [Required]
        [StringLength(150)]
        public string ProductName { get; set; }
            = string.Empty;


        public string? Description { get; set; }


        [Range(0.01, 999999999)]
        [Precision(18, 2)]
        public decimal Price { get; set; }


        [Range(0, int.MaxValue)]
        public int Stock { get; set; }


        public string? ImageUrl { get; set; }


        [NotMapped]
        public IFormFile? ImageFile { get; set; }


        public DateTime CreatedAt { get; set; }
            = DateTime.Now;


        // Category Foreign Key

        [Display(Name = "Category")]
        public int? CategoryId { get; set; }


        // Category Navigation Property

        public Category? Category { get; set; }
    }
}
