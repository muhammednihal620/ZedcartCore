
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;

namespace ZedcartCore.Controllers
{
    [Authorize(Policy = "AdminOnly")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }


        // ==================================
        // ADMIN DASHBOARD
        // ==================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {

            // ==================================
            // 1. PRODUCT STATISTICS
            // ==================================

            ViewBag.TotalProducts =
                await _context.Products.CountAsync();


            ViewBag.TotalStock =
                await _context.Products.SumAsync(p => p.Stock);


            ViewBag.OutOfStock =
                await _context.Products.CountAsync(
                    p => p.Stock == 0);


            // ==================================
            // 2. CATEGORY STATISTICS
            // ==================================

            ViewBag.TotalCategories =
                await _context.Categories.CountAsync();


            ViewBag.ActiveCategories =
                await _context.Categories.CountAsync(
                    c => c.IsActive);


            ViewBag.InactiveCategories =
                await _context.Categories.CountAsync(
                    c => !c.IsActive);


            // ==================================
            // 3. RETURN DASHBOARD VIEW
            // ==================================

            return View();
        }
    }
}
