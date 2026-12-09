
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoriesController(
        AppDbContext context,
        IWebHostEnvironment environment) : Controller
    {
        private readonly AppDbContext _context = context;

        private readonly IWebHostEnvironment _environment
            = environment;


        // 1. Category List

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .Include(c => c.Products)
                .AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            return View(categories);
        }


        // 2. Add Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("CategoryName,Description,IsActive")]
            Category category,
            IFormFile? imageFile)
        {
            category.CategoryName =
                category.CategoryName.Trim();

            if (string.IsNullOrWhiteSpace(
                category.CategoryName))
            {
                TempData["ErrorMessage"] =
                    "Category name is required.";

                return RedirectToAction("Index");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] =
                    "Please enter valid category details.";

                return RedirectToAction("Index");
            }

            bool exists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryName == category.CategoryName);

            if (exists)
            {
                TempData["ErrorMessage"] =
                    "Category already exists.";

                return RedirectToAction("Index");
            }

            try
            {
                if (imageFile != null)
                {
                    category.ImageUrl =
                        await SaveImage(imageFile);
                }

                category.CreatedAt = DateTime.UtcNow;

                _context.Categories.Add(category);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Category added successfully.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to save category.";
            }
            catch (IOException)
            {
                TempData["ErrorMessage"] =
                    "Unable to upload category image.";
            }

            return RedirectToAction("Index");
        }


        // 3. Edit Category - GET

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c =>
                    c.CategoryId == id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }


        // 4. Edit Category - POST

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("CategoryId,CategoryName,Description,IsActive")]
            Category model,
            IFormFile? imageFile)
        {
            if (id != model.CategoryId)
            {
                return BadRequest();
            }

            var category = await _context.Categories
                .FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            model.CategoryName =
                model.CategoryName.Trim();

            model.ImageUrl = category.ImageUrl;

            if (string.IsNullOrWhiteSpace(
                model.CategoryName))
            {
                ModelState.AddModelError(
                    "CategoryName",
                    "Category name is required.");
            }

            bool exists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryName == model.CategoryName
                    && c.CategoryId != id);

            if (exists)
            {
                ModelState.AddModelError(
                    "CategoryName",
                    "Category already exists.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                if (imageFile != null)
                {
                    category.ImageUrl =
                        await SaveImage(imageFile);
                }

                category.CategoryName =
                    model.CategoryName;

                category.Description =
                    model.Description;

                category.IsActive =
                    model.IsActive;

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Category updated successfully.";

                return RedirectToAction("Index");
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError("",
                    "Unable to update category.");
            }
            catch (IOException)
            {
                ModelState.AddModelError("",
                    "Unable to upload category image.");
            }

            return View(model);
        }


        // 5. Delete Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _context.Categories
                .FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            bool hasProducts = await _context.Products
                .AnyAsync(p => p.CategoryId == id);

            if (hasProducts)
            {
                TempData["ErrorMessage"] =
                    "Cannot delete category because " +
                    "products are assigned to it.";

                return RedirectToAction("Index");
            }

            try
            {
                _context.Categories.Remove(category);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Category deleted successfully.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to delete category.";
            }

            return RedirectToAction("Index");
        }


        // 6. Active / Inactive Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var category = await _context.Categories
                .FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            category.IsActive = !category.IsActive;

            try
            {
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    category.IsActive
                    ? "Category activated successfully."
                    : "Category deactivated successfully.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Unable to update category status.";
            }

            return RedirectToAction("Index");
        }


        // 7. Category Image Upload

        private async Task<string> SaveImage(
            IFormFile imageFile)
        {
            string[] allowedExtensions =
            {
                ".jpg",
                ".jpeg",
                ".png",
                ".webp"
            };

            string extension = Path.GetExtension(
                imageFile.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException(
                    "Only JPG, JPEG, PNG and WEBP " +
                    "images are allowed.");
            }

            if (imageFile.Length == 0 ||
                imageFile.Length > 5 * 1024 * 1024)
            {
                throw new InvalidOperationException(
                    "Image must be between 1 byte and 5 MB.");
            }

            string folder = Path.Combine(
                _environment.WebRootPath,
                "uploads",
                "categories");

            Directory.CreateDirectory(folder);

            string fileName =
                Guid.NewGuid().ToString() + extension;

            string filePath = Path.Combine(
                folder, fileName);

            await using var stream =
                new FileStream(
                    filePath,
                    FileMode.CreateNew);

            await imageFile.CopyToAsync(stream);

            return "/uploads/categories/" + fileName;
        }
    }
}
