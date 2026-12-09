
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ZedcartCore.Data;
using ZedcartCore.Models;
using ZedcartCore.Services;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class OrdersController(
        AppDbContext context,
        UserManager<ApplicationUser> userManager,
        InvoiceService invoiceService)
        : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly UserManager<ApplicationUser>
            _userManager = userManager;

        private readonly InvoiceService
            _invoiceService = invoiceService;


        // 1. Customer Order History

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }

            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.OrderDate)
                .AsNoTracking()
                .ToListAsync();

            return View(orders);
        }


        // 2. Individual Order Details

        [HttpGet]
        public async Task<IActionResult> Details(int id)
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


        // 3. Cancel Customer Order

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(
            int orderId)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }

            try
            {
                await using var transaction =
                    await _context.Database
                    .BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var order = await _context.Orders
                    .Include(o => o.OrderItems)
                    .FirstOrDefaultAsync(o =>
                        o.OrderId == orderId &&
                        o.UserId == userId);

                if (order == null)
                {
                    return NotFound();
                }

                if (order.OrderStatus != "Placed" &&
                    order.OrderStatus != "Preparing")
                {
                    TempData["ErrorMessage"] =
                        "This order cannot be cancelled.";

                    return RedirectToAction("Index");
                }

                if (order.PaymentMethod != "COD" ||
                    order.PaymentStatus != "Pending")
                {
                    TempData["ErrorMessage"] =
                        "Please contact support to cancel this order.";

                    return RedirectToAction("Index");
                }


                // Restore Product Stock

                foreach (var item in order.OrderItems)
                {
                    if (item.ProductId.HasValue)
                    {
                        var product = await _context.Products
                            .FindAsync(item.ProductId.Value);

                        if (product != null)
                        {
                            product.Stock += item.Quantity;
                        }
                    }
                }


                order.OrderStatus = "Cancelled";

                order.PaymentStatus = "Cancelled";

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    $"Order #{orderId} cancelled successfully.";

                return RedirectToAction("Index");
            }
            catch (Exception)
            {
                _context.ChangeTracker.Clear();

                TempData["ErrorMessage"] =
                    "Unable to cancel order. Please try again.";

                return RedirectToAction("Index");
            }
        }


        // 4. Download PDF Invoice

        [HttpGet]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> Invoice(int id)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
            {
                return Challenge();
            }


            // Find Customer Order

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


            // Block Cancelled Orders

            if (order.OrderStatus == "Cancelled")
            {
                TempData["ErrorMessage"] =
                    "Invoice is not available for cancelled orders.";

                return RedirectToAction("Index");
            }


            // Generate PDF Invoice

            try
            {
                byte[] pdfBytes =
                    _invoiceService.GenerateInvoice(order);


                // PDF File Name

                string fileName =
                    $"ZEDCART_Invoice_{order.OrderId}.pdf";


                // Download PDF

                return File(
                    pdfBytes,
                    "application/pdf",
                    fileName);
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices
                    .GetRequiredService<
                        ILogger<OrdersController>>();

                logger.LogError(
                    ex,
                    "Invoice generation failed for order {OrderId}",
                    id);

                TempData["ErrorMessage"] =
                    "Unable to generate invoice. Please try again.";

                return RedirectToAction("Index");
            }
        }
    }
}
