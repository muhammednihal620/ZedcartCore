
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;

namespace ZedcartCore.Controllers
{
    public class ShopController(
        AppDbContext context) : Controller
    {
        private readonly AppDbContext _context = context;


        // 1. Customer Product Listing
        // With Category Filter

        [HttpGet]
        public async Task<IActionResult> Index(
            int? categoryId)
        {
            // Load Active Categories

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.CategoryName)
                .ToListAsync();


            // Validate Selected Category

            if (categoryId.HasValue &&
                !categories.Any(c =>
                    c.CategoryId == categoryId.Value))
            {
                return NotFound();
            }


            // Load Visible Products

            var query = _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .Where(p =>
                    p.CategoryId == null ||
                    (p.Category != null &&
                     p.Category.IsActive));


            // Filter Products by Category

            if (categoryId.HasValue)
            {
                query = query.Where(p =>
                    p.CategoryId == categoryId.Value);
            }


            // Get Final Product List

            var products = await query
                .OrderByDescending(p => p.ProductId)
                .ToListAsync();


            // Send Category Details to View

            ViewBag.Categories = categories;

            ViewBag.SelectedCategoryId = categoryId;

            ViewBag.TotalProducts = products.Count;


            // Selected Category Name

            ViewBag.SelectedCategoryName =
                categories.FirstOrDefault(c =>
                    c.CategoryId == categoryId)
                    ?.CategoryName ?? "All Products";


            return View(products);
        }


        // 2. Product Details

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .FirstOrDefaultAsync(p =>
                    p.ProductId == id &&
                    (p.CategoryId == null ||
                     (p.Category != null &&
                      p.Category.IsActive)));


            if (product == null)
            {
                return NotFound();
            }


            return View(product);
        }
    }
}
