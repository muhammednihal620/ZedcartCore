
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CheckoutController(
        AppDbContext context,
        UserManager<ApplicationUser> userManager)
        : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly UserManager<ApplicationUser>
            _userManager = userManager;


        // ==================================
        // 1. NORMAL CART CHECKOUT
        // ==================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }


            // Load Cart with Product and Category

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .ThenInclude(p => p.Category)
                .Where(c => c.UserId == user.Id)
                .AsNoTracking()
                .ToListAsync();


            // Check Empty Cart

            if (!cartItems.Any())
            {
                TempData["ErrorMessage"] =
                    "Your cart is empty.";

                return RedirectToAction("Index", "Cart");
            }


            // Validate Category and Stock

            foreach (var item in cartItems)
            {
                if (!IsProductAvailable(item.Product))
                {
                    TempData["ErrorMessage"] =
                        item.Product.ProductName +
                        " is currently unavailable. " +
                        "Please remove it from your cart.";

                    return RedirectToAction("Index", "Cart");
                }


                if (item.Quantity < 1 ||
                    item.Quantity > item.Product.Stock)
                {
                    TempData["ErrorMessage"] =
                        item.Product.ProductName +
                        " has insufficient stock.";

                    return RedirectToAction("Index", "Cart");
                }
            }


            SetOrderSummary(cartItems);


            var model = new CheckoutViewModel
            {
                FullName = user.FullName ?? string.Empty,

                PhoneNumber = user.PhoneNumber
                    ?? string.Empty,

                PaymentMethod = "COD",

                IsBuyNow = false
            };

            return View(model);
        }


        // ==================================
        // 2. BUY NOW CHECKOUT
        // ==================================

        [HttpGet]
        public async Task<IActionResult> BuyNow(
            int productId,
            int quantity = 1)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }


            // Get Selected Product with Category

            var product = await _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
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

                return RedirectToAction("Index", "Cart");
            }


            // Validate Quantity and Stock

            if (quantity < 1 ||
                quantity > product.Stock)
            {
                TempData["ErrorMessage"] =
                    "Selected quantity is not available.";

                return RedirectToAction(
                    "Details",
                    "Shop",
                    new { id = productId });
            }


            // Prepare Temporary Checkout Item

            var checkoutItems = new List<CartItem>
            {
                new CartItem
                {
                    UserId = user.Id,

                    ProductId = product.ProductId,

                    Product = product,

                    Quantity = quantity
                }
            };


            // Prepare Order Summary

            SetOrderSummary(checkoutItems);


            // Prepare Checkout Model

            var model = new CheckoutViewModel
            {
                FullName = user.FullName ?? string.Empty,

                PhoneNumber = user.PhoneNumber
                    ?? string.Empty,

                PaymentMethod = "COD",

                IsBuyNow = true,

                ProductId = product.ProductId,

                Quantity = quantity
            };


            // Reuse Existing Checkout View

            return View("Index", model);
        }


        // ==================================
        // 3. PLACE CUSTOMER ORDER
        // ==================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(
            CheckoutViewModel model)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            // Validate Buy Now Input

            if (model.IsBuyNow &&
                (!model.ProductId.HasValue ||
                 model.ProductId.Value < 1 ||
                 model.Quantity < 1))
            {
                TempData["ErrorMessage"] =
                    "Invalid product or quantity.";

                return RedirectToAction("Index", "Cart");
            }


            try
            {
                // Start Database Transaction

                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);


                List<CartItem> checkoutItems;


                // ==============================
                // BUY NOW ORDER
                // ==============================

                if (model.IsBuyNow)
                {
                    var product = await _context.Products
                        .Include(p => p.Category)
                        .FirstOrDefaultAsync(p =>
                            p.ProductId == model.ProductId);


                    if (product == null)
                    {
                        await transaction.RollbackAsync();

                        TempData["ErrorMessage"] =
                            "Product is no longer available.";

                        return RedirectToAction(
                            "Index", "Cart");
                    }


                    // Temporary Checkout Item

                    checkoutItems = new List<CartItem>
                    {
                        new CartItem
                        {
                            UserId = userId,

                            ProductId = product.ProductId,

                            Product = product,

                            Quantity = model.Quantity
                        }
                    };
                }


                // ==============================
                // NORMAL CART ORDER
                // ==============================

                else
                {
                    checkoutItems = await _context.CartItems
                        .Include(c => c.Product)
                        .ThenInclude(p => p.Category)
                        .Where(c => c.UserId == userId)
                        .ToListAsync();


                    if (!checkoutItems.Any())
                    {
                        await transaction.RollbackAsync();

                        TempData["ErrorMessage"] =
                            "Your cart is empty.";

                        return RedirectToAction(
                            "Index", "Cart");
                    }
                }


                // ==================================
                // FINAL CATEGORY AND STOCK VALIDATION
                // ==================================

                foreach (var item in checkoutItems)
                {
                    // Validate Category Availability

                    if (!IsProductAvailable(item.Product))
                    {
                        await transaction.RollbackAsync();

                        TempData["ErrorMessage"] =
                            item.Product.ProductName +
                            " is currently unavailable. " +
                            "Order could not be placed.";

                        return RedirectToAction(
                            "Index", "Cart");
                    }


                    // Validate Available Stock

                    if (item.Quantity < 1 ||
                        item.Quantity > item.Product.Stock)
                    {
                        await transaction.RollbackAsync();

                        TempData["ErrorMessage"] =
                            item.Product.ProductName +
                            " has insufficient stock.";

                        if (model.IsBuyNow)
                        {
                            return RedirectToAction(
                                "Details",
                                "Shop",
                                new { id = model.ProductId });
                        }

                        return RedirectToAction(
                            "Index", "Cart");
                    }
                }


                // Validate Delivery Address

                if (!ModelState.IsValid)
                {
                    SetOrderSummary(checkoutItems);

                    await transaction.RollbackAsync();

                    return View("Index", model);
                }


                // Calculate Total Using Database Price

                decimal totalAmount = checkoutItems.Sum(
                    c => c.Product.Price * c.Quantity);


                // Create New Order

                var order = new Order
                {
                    UserId = userId,

                    FullName = model.FullName,

                    PhoneNumber = model.PhoneNumber,

                    HouseName = model.HouseName,

                    Street = model.Street,

                    Landmark = model.Landmark,

                    City = model.City,

                    District = model.District,

                    State = model.State,

                    Pincode = model.Pincode,

                    TotalAmount = totalAmount,

                    PaymentMethod = "COD",

                    PaymentStatus = "Pending",

                    OrderStatus = "Placed",

                    OrderDate = DateTime.UtcNow
                };


                // Create Order Items

                foreach (var item in checkoutItems)
                {
                    var orderItem = new OrderItem
                    {
                        ProductId = item.ProductId,

                        ProductName =
                            item.Product.ProductName,

                        ImageUrl =
                            item.Product.ImageUrl,

                        Price =
                            item.Product.Price,

                        Quantity =
                            item.Quantity,

                        Subtotal =
                            item.Product.Price *
                            item.Quantity
                    };


                    // Add Product to Order

                    order.OrderItems.Add(orderItem);


                    // Reduce Available Stock

                    item.Product.Stock -= item.Quantity;
                }


                // Add Order to Database

                _context.Orders.Add(order);


                // Clear Cart Only for Normal Cart Checkout

                if (!model.IsBuyNow)
                {
                    _context.CartItems.RemoveRange(
                        checkoutItems);
                }


                // Save All Changes

                await _context.SaveChangesAsync();


                // Complete Transaction

                await transaction.CommitAsync();


                // Redirect to Success Page

                return RedirectToAction(
                    "Success",
                    new { id = order.OrderId });
            }
            catch (Exception)
            {
                // Uncommitted Transaction Is Disposed

                _context.ChangeTracker.Clear();

                TempData["ErrorMessage"] =
                    "Unable to place order. Please try again.";


                return RedirectToAction("Index", "Cart");
            }
        }


        // ==================================
        // 4. DISPLAY ORDER SUCCESS
        // ==================================

        [HttpGet]
        public async Task<IActionResult> Success(int id)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .AsNoTracking()
                .FirstOrDefaultAsync(o =>
                    o.OrderId == id &&
                    o.UserId == userId);


            if (order == null)
            {
                return NotFound();
            }


            return View(order);
        }


        // ==================================
        // 5. PREPARE ORDER SUMMARY
        // ==================================

        private void SetOrderSummary(
            List<CartItem> cartItems)
        {
            ViewBag.CartItems = cartItems;

            ViewBag.TotalAmount = cartItems.Sum(
                c => c.Product.Price * c.Quantity);

            ViewBag.TotalQuantity = cartItems.Sum(
                c => c.Quantity);
        }


        // ==================================
        // 6. CHECK CATEGORY AVAILABILITY
        // ==================================

        private static bool IsProductAvailable(
            Product product)
        {
            return product.CategoryId == null ||
                   (product.Category != null &&
                    product.Category.IsActive);
        }
    }
}
