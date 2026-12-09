
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.ViewComponents
{
    public class CartCountViewComponent(
        AppDbContext context,
        UserManager<ApplicationUser> userManager)
        : ViewComponent
    {
        private readonly AppDbContext _context = context;

        private readonly UserManager<ApplicationUser>
            _userManager = userManager;

        public async Task<IViewComponentResult> InvokeAsync()
        {
            int cartCount = 0;

            var userId = _userManager.GetUserId(
                HttpContext.User);

            if (userId != null &&
                HttpContext.User.IsInRole("Customer"))
            {
                cartCount = await _context.CartItems
                    .Where(c => c.UserId == userId)
                    .SumAsync(c => c.Quantity);
            }

            return Content(cartCount.ToString());
        }
    }
}
