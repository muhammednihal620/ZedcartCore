
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;

namespace ZedcartCore.ViewComponents
{
    public class CategoryMenuViewComponent(
        AppDbContext context) : ViewComponent
    {
        private readonly AppDbContext _context = context;


        public async Task<IViewComponentResult> InvokeAsync()
        {
            // Load Active Categories

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.CategoryName)
                .ToListAsync();


            // Send Categories to Component View

            return View(categories);
        }
    }
}
