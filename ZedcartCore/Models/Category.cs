
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ZedcartCore.Models
{
    [Index(nameof(CategoryName), IsUnique = true)]
    public class Category
    {
        [Key]
        public int CategoryId { get; set; }


        [Required(ErrorMessage = "Category name is required")]
        [StringLength(100)]
        [Display(Name = "Category Name")]
        public string CategoryName { get; set; }
            = string.Empty;


        [StringLength(500)]
        public string? Description { get; set; }


        public string? ImageUrl { get; set; }


        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;


        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;


        public ICollection<Product> Products { get; set; }
            = new List<Product>();
    }
}
