
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;
using ZedcartCore.Services;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminOrdersController(
        AppDbContext context,
        InvoiceService invoiceService)
        : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly InvoiceService
            _invoiceService = invoiceService;


        // 1. Manage All Orders

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            string? status)
        {
            ViewBag.TotalOrders =
                await _context.Orders.CountAsync();

            ViewBag.PlacedOrders =
                await _context.Orders.CountAsync(o =>
                    o.OrderStatus == "Placed");

            ViewBag.PreparingOrders =
                await _context.Orders.CountAsync(o =>
                    o.OrderStatus == "Preparing");

            ViewBag.ShippedOrders =
                await _context.Orders.CountAsync(o =>
                    o.OrderStatus == "Shipped");

            ViewBag.DeliveredOrders =
                await _context.Orders.CountAsync(o =>
                    o.OrderStatus == "Delivered");

            ViewBag.CancelledOrders =
                await _context.Orders.CountAsync(o =>
                    o.OrderStatus == "Cancelled");


            var query = _context.Orders
                .Include(o => o.OrderItems)
                .AsNoTracking()
                .AsQueryable();


            // Search Orders

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                if (int.TryParse(search, out int orderId))
                {
                    query = query.Where(o =>
                        o.OrderId == orderId ||
                        o.PhoneNumber.Contains(search));
                }
                else
                {
                    query = query.Where(o =>
                        o.FullName.Contains(search) ||
                        o.PhoneNumber.Contains(search));
                }
            }


            // Filter Orders

            if (!string.IsNullOrWhiteSpace(status) &&
                status != "All")
            {
                query = query.Where(o =>
                    o.OrderStatus == status);
            }


            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            ViewBag.Search = search;

            ViewBag.Status = status ?? "All";

            return View(orders);
        }


        // 2. Admin Order Details

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .AsNoTracking()
                .FirstOrDefaultAsync(o =>
                    o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }


        // 3. Update Order Status

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(
            int orderId,
            string status)
        {
            var order = await _context.Orders
                .AsNoTracking()
                .FirstOrDefaultAsync(o =>
                    o.OrderId == orderId);

            if (order == null)
            {
                return NotFound();
            }


            bool isValidTransition =
                (order.OrderStatus, status) switch
                {
                    ("Placed", "Preparing") => true,

                    ("Preparing", "Shipped") => true,

                    ("Shipped", "Delivered") => true,

                    _ => false
                };


            if (!isValidTransition)
            {
                TempData["ErrorMessage"] =
                    "Invalid order status change.";

                return RedirectToAction("Index");
            }


            int updatedRows = await _context.Orders
                .Where(o =>
                    o.OrderId == orderId &&
                    o.OrderStatus == order.OrderStatus)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        o => o.OrderStatus,
                        status));


            if (updatedRows == 0)
            {
                TempData["ErrorMessage"] =
                    "Order status has changed. Please try again.";

                return RedirectToAction("Index");
            }


            TempData["SuccessMessage"] =
                $"Order #{orderId} status updated to {status}.";

            return RedirectToAction("Index");
        }


        // 4. Admin Download Invoice

        [HttpGet]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> Invoice(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .AsNoTracking()
                .FirstOrDefaultAsync(o =>
                    o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }


            if (order.OrderStatus == "Cancelled")
            {
                TempData["ErrorMessage"] =
                    "Invoice is not available for cancelled orders.";

                return RedirectToAction("Index");
            }


            try
            {
                byte[] pdfBytes =
                    _invoiceService.GenerateInvoice(order);

                string fileName =
                    $"ZEDCART_Invoice_{order.OrderId}.pdf";

                return File(
                    pdfBytes,
                    "application/pdf",
                    fileName);
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices
                    .GetRequiredService<
                        ILogger<AdminOrdersController>>();

                logger.LogError(
                    ex,
                    "Admin invoice generation failed for order {OrderId}",
                    id);

                TempData["ErrorMessage"] =
                    "Unable to generate invoice. Please try again.";

                return RedirectToAction("Index");
            }
        }


        // 5. Confirm COD Payment

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsPaid(
            int orderId)
        {
            try
            {
                // Find Order

                var order = await _context.Orders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o =>
                        o.OrderId == orderId);

                if (order == null)
                {
                    return NotFound();
                }


                // Validate Payment Method

                if (order.PaymentMethod != "COD")
                {
                    TempData["ErrorMessage"] =
                        "Only COD payments can be confirmed manually.";

                    return RedirectToAction("Index");
                }


                // Check Delivery Status

                if (order.OrderStatus != "Delivered")
                {
                    TempData["ErrorMessage"] =
                        "Payment can only be confirmed after delivery.";

                    return RedirectToAction("Index");
                }


                // Prevent Duplicate Confirmation

                if (order.PaymentStatus == "Paid")
                {
                    TempData["ErrorMessage"] =
                        "Payment is already confirmed.";

                    return RedirectToAction("Index");
                }


                // Validate Pending Payment

                if (order.PaymentStatus != "Pending")
                {
                    TempData["ErrorMessage"] =
                        "Invalid payment status.";

                    return RedirectToAction("Index");
                }


                // Update Payment Status Safely

                int updatedRows = await _context.Orders
                    .Where(o =>
                        o.OrderId == orderId &&
                        o.OrderStatus == "Delivered" &&
                        o.PaymentMethod == "COD" &&
                        o.PaymentStatus == "Pending")
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(
                            o => o.PaymentStatus,
                            "Paid"));


                if (updatedRows == 0)
                {
                    TempData["ErrorMessage"] =
                        "Payment status has changed. Please refresh.";

                    return RedirectToAction("Index");
                }


                TempData["SuccessMessage"] =
                    $"Payment for Order #{orderId} confirmed successfully.";

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices
                    .GetRequiredService<
                        ILogger<AdminOrdersController>>();

                logger.LogError(
                    ex,
                    "Payment confirmation failed for order {OrderId}",
                    orderId);

                TempData["ErrorMessage"] =
                    "Unable to confirm payment. Please try again.";

                return RedirectToAction("Index");
            }
        }
    }
}
