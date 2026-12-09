
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ProductsController(
        AppDbContext context,
        IWebHostEnvironment environment) : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly IWebHostEnvironment _environment
            = environment;


        // 1. Show Products

        [HttpGet]
        public IActionResult Index()
        {
            LoadCategories();

            var products = _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .ToList();

            return View(products);
        }


        // 2. Save Product with Image and Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(
            [Bind("ProductName,Description,Price,Stock,CategoryId,ImageFile")]
            Product product)
        {
            ValidateCategory(product.CategoryId);

            if (ModelState.IsValid &&
                product.ImageFile != null)
            {
                string? imagePath =
                    SaveImage(product.ImageFile);

                if (imagePath == null)
                {
                    ModelState.AddModelError(
                        "ImageFile",
                        "Invalid image file.");
                }
                else
                {
                    product.ImageUrl = imagePath;
                }
            }

            if (ModelState.IsValid)
            {
                _context.Products.Add(product);

                _context.SaveChanges();

                return RedirectToAction("Index");
            }

            LoadCategories(product.CategoryId);

            var products = _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .ToList();

            return View("Index", products);
        }


        // 3. Edit Product - GET

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var product = _context.Products
                .Include(p => p.Category)
                .FirstOrDefault(p => p.ProductId == id);

            if (product == null)
            {
                return NotFound();
            }

            LoadCategories(
                product.CategoryId,
                product.CategoryId);

            return View(product);
        }


        // 4. Update Product with Image and Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(
            [Bind("ProductId,ProductName,Description,Price,Stock,CategoryId,ImageFile")]
            Product product)
        {
            var existingProduct =
                _context.Products.Find(product.ProductId);

            if (existingProduct == null)
            {
                return NotFound();
            }

            ValidateCategory(
                product.CategoryId,
                existingProduct.CategoryId);

            product.ImageUrl =
                existingProduct.ImageUrl;

            if (ModelState.IsValid &&
                product.ImageFile != null)
            {
                string? imagePath =
                    SaveImage(product.ImageFile);

                if (imagePath == null)
                {
                    ModelState.AddModelError(
                        "ImageFile",
                        "Invalid image file.");
                }
                else
                {
                    product.ImageUrl = imagePath;
                }
            }

            if (ModelState.IsValid)
            {
                existingProduct.ProductName =
                    product.ProductName;

                existingProduct.Description =
                    product.Description;

                existingProduct.Price =
                    product.Price;

                existingProduct.Stock =
                    product.Stock;

                existingProduct.ImageUrl =
                    product.ImageUrl;

                existingProduct.CategoryId =
                    product.CategoryId;

                _context.SaveChanges();

                return RedirectToAction("Index");
            }

            LoadCategories(
                product.CategoryId,
                existingProduct.CategoryId);

            return View(product);
        }


        // 5. Delete Product

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var product = _context.Products.Find(id);

            if (product == null)
            {
                return NotFound();
            }

            _context.Products.Remove(product);

            _context.SaveChanges();

            return RedirectToAction("Index");
        }


        // 6. Load Categories for Dropdown

        private void LoadCategories(
            int? selectedCategoryId = null,
            int? existingCategoryId = null)
        {
            var categories = _context.Categories
                .Where(c =>
                    c.IsActive ||
                    c.CategoryId == existingCategoryId)
                .OrderBy(c => c.CategoryName)
                .Select(c => new
                {
                    c.CategoryId,

                    CategoryName = c.IsActive
                        ? c.CategoryName
                        : c.CategoryName + " (Inactive)"
                })
                .ToList();

            ViewBag.Categories = new SelectList(
                categories,
                "CategoryId",
                "CategoryName",
                selectedCategoryId);
        }


        // 7. Validate Selected Category

        private void ValidateCategory(
            int? categoryId,
            int? existingCategoryId = null)
        {
            if (!categoryId.HasValue)
            {
                return;
            }

            bool validCategory = _context.Categories
                .Any(c =>
                    c.CategoryId == categoryId.Value &&
                    (c.IsActive ||
                     c.CategoryId == existingCategoryId));

            if (!validCategory)
            {
                ModelState.AddModelError(
                    "CategoryId",
                    "Please select a valid active category.");
            }
        }


        // 8. Save Image in wwwroot/uploads

        private string? SaveImage(IFormFile imageFile)
        {
            if (imageFile == null ||
                imageFile.Length == 0)
            {
                return null;
            }

            string[] allowedExtensions =
            [
                ".jpg",
                ".jpeg",
                ".png",
                ".webp"
            ];

            string extension = Path.GetExtension(
                imageFile.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                return null;
            }

            if (imageFile.Length > 5 * 1024 * 1024)
            {
                return null;
            }

            string uploadsFolder = Path.Combine(
                _environment.WebRootPath,
                "uploads");

            Directory.CreateDirectory(uploadsFolder);

            string uniqueFileName =
                Guid.NewGuid().ToString() + extension;

            string filePath = Path.Combine(
                uploadsFolder,
                uniqueFileName);

            using (var fileStream = new FileStream(
                filePath,
                FileMode.CreateNew))
            {
                imageFile.CopyTo(fileStream);
            }

            return "/uploads/" + uniqueFileName;
        }
    }
}
