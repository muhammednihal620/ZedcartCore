
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController(
        AppDbContext context,
        UserManager<ApplicationUser> userManager) : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly UserManager<ApplicationUser>
            _userManager = userManager;


        // 1. Display Customer Cart

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .ThenInclude(p => p.Category)
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.AddedAt)
                .AsNoTracking()
                .ToListAsync();


            // Check Unavailable Products

            ViewBag.HasUnavailableProducts =
                cartItems.Any(c =>
                    !IsProductAvailable(c.Product));


            return View(cartItems);
        }


        // 2. Add Product to Cart

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(
            int productId, int quantity = 1)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            // Load Product with Category

            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p =>
                    p.ProductId == productId);


            if (product == null)
            {
                return NotFound();
            }


            // Validate Category Availability

            if (!IsProductAvailable(product))
            {
                TempData["ErrorMessage"] =
                    "This product is currently unavailable.";

                return RedirectToAction("Index");
            }


            // Validate Quantity

            if (quantity < 1 ||
                quantity > product.Stock)
            {
                TempData["ErrorMessage"] =
                    "Requested quantity is not available.";

                return RedirectToAction(
                    "Details", "Shop",
                    new { id = productId });
            }


            // Check Existing Cart Item

            var existingItem = await _context.CartItems
                .FirstOrDefaultAsync(c =>
                    c.UserId == userId &&
                    c.ProductId == productId);


            if (existingItem != null)
            {
                // Check Total Quantity Against Stock

                if (quantity > product.Stock -
                    existingItem.Quantity)
                {
                    TempData["ErrorMessage"] =
                        "You cannot add more than available stock.";

                    return RedirectToAction(
                        "Details", "Shop",
                        new { id = productId });
                }


                // Update Existing Quantity

                existingItem.Quantity += quantity;
            }
            else
            {
                // Create New Cart Item

                var cartItem = new CartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = quantity,
                    AddedAt = DateTime.UtcNow
                };

                _context.CartItems.Add(cartItem);
            }


            // Save Changes

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to update cart. Please try again.";

                return RedirectToAction(
                    "Details", "Shop",
                    new { id = productId });
            }


            TempData["SuccessMessage"] =
                "Product added to cart successfully.";


            return RedirectToAction(
                "Details", "Shop",
                new { id = productId });
        }


        // 3. Update Cart Quantity

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(
            int cartItemId, int quantity)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            // Load Cart Item with Product and Category

            var cartItem = await _context.CartItems
                .Include(c => c.Product)
                .ThenInclude(p => p.Category)
                .FirstOrDefaultAsync(c =>
                    c.CartItemId == cartItemId &&
                    c.UserId == userId);


            if (cartItem == null)
            {
                return NotFound();
            }


            // Validate Category Availability

            if (!IsProductAvailable(cartItem.Product))
            {
                TempData["ErrorMessage"] =
                    "This product is currently unavailable. " +
                    "Please remove it from your cart.";

                return RedirectToAction("Index");
            }


            // Validate Available Stock

            if (quantity < 1 ||
                quantity > cartItem.Product.Stock)
            {
                TempData["ErrorMessage"] =
                    "Requested quantity is not available.";

                return RedirectToAction("Index");
            }


            // Update Quantity

            cartItem.Quantity = quantity;


            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to update quantity. Please try again.";

                return RedirectToAction("Index");
            }


            TempData["SuccessMessage"] =
                "Cart quantity updated successfully.";


            return RedirectToAction("Index");
        }


        // 4. Remove Product from Cart

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(
            int cartItemId)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(c =>
                    c.CartItemId == cartItemId &&
                    c.UserId == userId);


            if (cartItem == null)
            {
                return NotFound();
            }


            // Remove Cart Item

            _context.CartItems.Remove(cartItem);


            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to remove product. Please try again.";

                return RedirectToAction("Index");
            }


            TempData["SuccessMessage"] =
                "Product removed from cart.";


            return RedirectToAction("Index");
        }


        // 5. Check Product Category Availability

        private static bool IsProductAvailable(
            Product product)
        {
            return product.CategoryId == null ||
                   (product.Category != null &&
                    product.Category.IsActive);
        }
    }
}
