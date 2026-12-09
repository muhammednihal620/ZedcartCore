
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Controllers
{
    public class HomeController(
        AppDbContext context) : Controller
    {
        private readonly AppDbContext _context = context;

        // ==================================
        // 1. HOME PAGE
        // ==================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // Load Active Categories

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            // Load Latest Available Products

            var products = await _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .Where(p =>
                    p.CategoryId == null ||
                    (p.Category != null &&
                     p.Category.IsActive))
                .OrderByDescending(p => p.ProductId)
                .Take(8)
                .ToListAsync();

            ViewBag.Categories = categories;

            return View(products);
        }

        // ==================================
        // 2. PRIVACY PAGE
        // ==================================

        public IActionResult Privacy()
        {
            return View();
        }

        // ==================================
        // 3. ERROR PAGE
        // ==================================

        [AllowAnonymous]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            Response.StatusCode =
                StatusCodes.Status500InternalServerError;

            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id
                    ?? HttpContext.TraceIdentifier
            });
        }
    }
}
