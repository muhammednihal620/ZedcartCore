using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using ZedcartCore.Models;
using ZedcartCore.Services;

namespace ZedcartCore.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser>
            _signInManager;

        private readonly UserManager<ApplicationUser>
            _userManager;

        private readonly OtpService _otpService;
        private readonly AppDbContext _context;

        private const string PendingCustomerEmailKey = "PendingRegistrationEmail";
        private const string PendingCustomerStampKey = "PendingRegistrationSecurityStamp";

        // Customer Pending Session Keys
        private const string PendingUserKey =
            "PendingRegistrationUserId";

        private const string PendingExpiryKey =
            "PendingRegistrationExpiry";

        // Admin Pending Session Keys
        private const string PendingAdminUserKey =
            "PendingAdminUserId";

        private const string PendingAdminExpiryKey =
            "PendingAdminExpiry";

        private const string PendingAdminStampKey =
            "PendingAdminSecurityStamp";

        private const string PendingAdminEmailKey =
            "PendingAdminEmail";

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            OtpService otpService,
            AppDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _otpService = otpService;
            _context = context;
        }

        // ==========================================
        // CUSTOMER REGISTRATION - GET
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        // ==========================================
        // CUSTOMER REGISTRATION - POST
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(
            RegisterViewModel model)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            ClearPendingRegistration();
            ClearPendingAdmin();

            string email = model.Email.Trim();

            var existingUser =
                await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to register with these details. " +
                    "If you already have an account, please login.");

                return View(model);
            }

            var user = new ApplicationUser
            {
                FullName = model.FullName.Trim(),
                UserName = email,
                Email = email,
                PhoneNumber = model.PhoneNumber.Trim(),
                EmailConfirmed = false
            };

            var result =
                await _userManager.CreateAsync(
                    user,
                    model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return View(model);
            }

            var roleResult =
                await _userManager.AddToRoleAsync(
                    user,
                    "Customer");

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);

                ModelState.AddModelError(
                    string.Empty,
                    "Unable to complete registration. " +
                    "Please try again.");

                return View(model);
            }

            await SetPendingRegistrationAsync(user);

            var otpResult =
                await _otpService.GenerateAndSendOtpAsync(
                    user.Id,
                    user.Email!,
                    OtpService.RegistrationPurpose);

            if (otpResult.Success)
            {
                TempData["SuccessMessage"] =
                    "Registration successful. " +
                    "Please verify your email.";
            }
            else
            {
                TempData["ErrorMessage"] =
                    "Account created, but OTP could not be sent. " +
                    otpResult.Message;
            }

            return RedirectToAction("VerifyOtp");
        }

        // ==========================================
        // CUSTOMER OTP VERIFICATION - GET
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> VerifyOtp()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            var user = await GetPendingCustomerAsync();

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "Verification session expired. " +
                    "Please login to continue.";

                return RedirectToAction("Login");
            }

            if (user.EmailConfirmed)
            {
                ClearPendingRegistration();

                TempData["SuccessMessage"] =
                    "Email already verified. Please login.";

                return RedirectToAction("Login");
            }

            var model = new VerifyOtpViewModel
            {
                Email = user.Email!
            };

            return await ShowOtpViewAsync(user, model);
        }

        // ==========================================
        // CUSTOMER OTP VERIFICATION - POST
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> VerifyOtp(
            VerifyOtpViewModel model)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            var user = await GetPendingCustomerAsync();

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "Verification session expired. " +
                    "Please login to continue.";

                return RedirectToAction("Login");
            }

            if (user.EmailConfirmed)
            {
                ClearPendingRegistration();

                return RedirectToAction("Login");
            }

            // Use email from server-side account
            model.Email = user.Email!;

            ModelState.Remove(nameof(model.Email));

            if (!ModelState.IsValid)
            {
                ModelState.Remove(nameof(model.Otp));

                model.Otp = string.Empty;

                ModelState.AddModelError(
                    nameof(model.Otp),
                    "Please enter a valid 6-digit OTP.");

                return await ShowOtpViewAsync(user, model);
            }

            var otpResult =
                await _otpService.VerifyOtpAsync(
                    user.Id,
                    user.Email!,
                    OtpService.RegistrationPurpose,
                    model.Otp);

            if (!otpResult.Success)
            {
                ModelState.Remove(nameof(model.Otp));

                model.Otp = string.Empty;

                ModelState.AddModelError(
                    nameof(model.Otp),
                    otpResult.Message);

                return await ShowOtpViewAsync(user, model);
            }

            // Revalidate account after successful OTP consumption.
            user = await GetPendingCustomerAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "Account security details changed. Please login again.";
                return RedirectToAction("Login");
            }

            if (user.EmailConfirmed)
            {
                ClearPendingRegistration();
                return RedirectToAction("Login");
            }

            user.EmailConfirmed = true;

            var updateResult =
                await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                TempData["ErrorMessage"] =
                    "Unable to confirm your email. " +
                    "Please request a new OTP and try again.";

                return RedirectToAction("VerifyOtp");
            }

            ClearPendingRegistration();

            TempData["SuccessMessage"] =
                "Email verified successfully. You can now login.";

            return RedirectToAction("Login");
        }

        // ==========================================
        // CUSTOMER RESEND OTP
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendOtp()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            var user = await GetPendingCustomerAsync();

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "Verification session expired. " +
                    "Please login to continue.";

                return RedirectToAction("Login");
            }

            if (user.EmailConfirmed)
            {
                ClearPendingRegistration();

                return RedirectToAction("Login");
            }

            var result =
                await _otpService.GenerateAndSendOtpAsync(
                    user.Id,
                    user.Email!,
                    OtpService.RegistrationPurpose);

            if (result.Success)
            {
                TempData["SuccessMessage"] =
                    "New OTP sent successfully.";
            }
            else
            {
                TempData["ErrorMessage"] =
                    result.Message;
            }

            return RedirectToAction("VerifyOtp");
        }

        // ==========================================
        // LOGIN - GET
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Index", "Home");
            }

            // Cancel previous incomplete login
            ClearPendingRegistration();
            ClearPendingAdmin();

            return View();
        }

        // ==========================================
        // LOGIN - POST
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            LoginViewModel model)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Index", "Home");
            }

            ClearPendingRegistration();
            ClearPendingAdmin();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user =
                await _userManager.FindByEmailAsync(
                    model.Email.Trim());

            if (user == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View(model);
            }

            bool isAdmin =
                await _userManager.IsInRoleAsync(
                    user,
                    "Admin");

            bool isCustomer =
                await _userManager.IsInRoleAsync(
                    user,
                    "Customer");

            // ======================================
            // ADMIN LOGIN - PASSWORD CHECK ONLY
            // ======================================

            if (isAdmin)
            {
                var passwordResult =
                    await _signInManager
                        .CheckPasswordSignInAsync(
                            user,
                            model.Password,
                            lockoutOnFailure: true);

                if (!passwordResult.Succeeded)
                {
                    if (passwordResult.IsLockedOut)
                    {
                        ModelState.AddModelError(
                            string.Empty,
                            "Account temporarily locked. " +
                            "Please try again later.");
                    }
                    else
                    {
                        ModelState.AddModelError(
                            string.Empty,
                            "Invalid email or password.");
                    }

                    return View(model);
                }

                if (string.IsNullOrWhiteSpace(user.Email))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Admin email is not configured.");

                    return View(model);
                }

                // Create pending session only.
                // Do not create authentication cookie.
                await SetPendingAdminAsync(user);

                var adminOtpResult =
                    await _otpService.GenerateAndSendOtpAsync(
                        user.Id,
                        user.Email!,
                        OtpService.AdminLoginPurpose);

                if (adminOtpResult.Success)
                {
                    TempData["SuccessMessage"] =
                        "Password verified. " +
                        "Please enter the OTP sent to your email.";
                }
                else
                {
                    TempData["ErrorMessage"] =
                        adminOtpResult.Message;
                }

                return RedirectToAction("AdminVerifyOtp");
            }

            // ======================================
            // REJECT ACCOUNTS WITHOUT VALID ROLE
            // ======================================

            if (!isCustomer)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View(model);
            }

            // ======================================
            // UNVERIFIED CUSTOMER LOGIN
            // ======================================

            if (!user.EmailConfirmed)
            {
                var passwordResult =
                    await _signInManager
                        .CheckPasswordSignInAsync(
                            user,
                            model.Password,
                            lockoutOnFailure: true);

                if (!passwordResult.Succeeded)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Invalid email or password.");

                    return View(model);
                }

                await SetPendingRegistrationAsync(user);

                var otpResult =
                    await _otpService.GenerateAndSendOtpAsync(
                        user.Id,
                        user.Email!,
                        OtpService.RegistrationPurpose);

                if (otpResult.Success)
                {
                    TempData["SuccessMessage"] =
                        "Please verify your email before logging in.";
                }
                else
                {
                    TempData["ErrorMessage"] =
                        otpResult.Message;
                }

                return RedirectToAction("VerifyOtp");
            }

            // ======================================
            // VERIFIED CUSTOMER NORMAL LOGIN
            // ======================================

            var result =
                await _signInManager.PasswordSignInAsync(
                    user,
                    model.Password,
                    model.RememberMe,
                    lockoutOnFailure: true);

            if (result.Succeeded)
            {
                ClearPendingRegistration();
                ClearPendingAdmin();

                return RedirectToAction("Index", "Home");
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Account temporarily locked. " +
                    "Please try again later.");

                return View(model);
            }

            ModelState.AddModelError(
                string.Empty,
                "Invalid email or password.");

            return View(model);
        }

        // ==========================================
        // ADMIN OTP VERIFICATION - GET
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> AdminVerifyOtp()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Index", "Home");
            }

            var admin = await GetPendingAdminAsync();

            if (admin == null)
            {
                TempData["ErrorMessage"] =
                    "Admin verification session expired. " +
                    "Please login again.";

                return RedirectToAction("Login");
            }

            var model = new AdminVerifyOtpViewModel
            {
                Email = admin.Email!
            };

            return await ShowAdminOtpViewAsync(
                admin,
                model);
        }

        // ==========================================
        // ADMIN OTP VERIFICATION - POST
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public async Task<IActionResult> AdminVerifyOtp(
            AdminVerifyOtpViewModel model)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Index", "Home");
            }

            var admin = await GetPendingAdminAsync();

            if (admin == null)
            {
                TempData["ErrorMessage"] =
                    "Admin verification session expired. " +
                    "Please login again.";

                return RedirectToAction("Login");
            }

            // Never trust email from browser
            model.Email = admin.Email!;

            ModelState.Remove(nameof(model.Email));

            if (!ModelState.IsValid)
            {
                ModelState.Remove(nameof(model.Otp));

                model.Otp = string.Empty;

                ModelState.AddModelError(
                    nameof(model.Otp),
                    "Please enter a valid 6-digit OTP.");

                return await ShowAdminOtpViewAsync(
                    admin,
                    model);
            }

            // Verify AdminLogin OTP only
            var otpResult =
                await _otpService.VerifyOtpAsync(
                    admin.Id,
                    admin.Email!,
                    OtpService.AdminLoginPurpose,
                    model.Otp);

            if (!otpResult.Success)
            {
                ModelState.Remove(nameof(model.Otp));

                model.Otp = string.Empty;

                ModelState.AddModelError(
                    nameof(model.Otp),
                    otpResult.Message);

                return await ShowAdminOtpViewAsync(
                    admin,
                    model);
            }

            // Reload account and check current security state
            admin = await GetPendingAdminAsync();

            if (admin == null)
            {
                TempData["ErrorMessage"] =
                    "Admin account security details changed. " +
                    "Please login again.";

                return RedirectToAction("Login");
            }

            // Confirm Admin email ownership
            if (!admin.EmailConfirmed)
            {
                admin.EmailConfirmed = true;

                var updateResult =
                    await _userManager.UpdateAsync(admin);

                if (!updateResult.Succeeded)
                {
                    ClearPendingAdmin();

                    TempData["ErrorMessage"] =
                        "Unable to confirm Admin email. " +
                        "Please login again.";

                    return RedirectToAction("Login");
                }
            }

            // Clear incomplete authentication sessions
            ClearPendingAdmin();
            ClearPendingRegistration();

            // Create authentication cookie ONLY after OTP success
            await _signInManager.SignInWithClaimsAsync(
                admin,
                isPersistent: false,
                additionalClaims: new[]
                {
                    new Claim("zedcart:admin_otp", "verified")
                });

            TempData["SuccessMessage"] =
                "Admin login verified successfully.";

            return RedirectToAction("Index", "Admin");
        }

        // ==========================================
        // ADMIN RESEND OTP
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminResendOtp()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Index", "Home");
            }

            var admin = await GetPendingAdminAsync();

            if (admin == null)
            {
                TempData["ErrorMessage"] =
                    "Admin verification session expired. " +
                    "Please login again.";

                return RedirectToAction("Login");
            }

            var result =
                await _otpService.GenerateAndSendOtpAsync(
                    admin.Id,
                    admin.Email!,
                    OtpService.AdminLoginPurpose);

            if (result.Success)
            {
                TempData["SuccessMessage"] =
                    "New Admin OTP sent successfully.";
            }
            else
            {
                TempData["ErrorMessage"] =
                    result.Message;
            }

            return RedirectToAction("AdminVerifyOtp");
        }

        // ==========================================
        // LOGOUT
        // ==========================================

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            ClearPendingRegistration();
            ClearPendingAdmin();

            HttpContext.Session.Clear();

            await _signInManager.SignOutAsync();

            return RedirectToAction("Index", "Home");
        }

        // ==========================================
        // ACCESS DENIED
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = 403;

            return View();
        }

        // ==========================================
        // CUSTOMER SESSION - CREATE
        // ==========================================

        private async Task SetPendingRegistrationAsync(ApplicationUser user)
        {
            ClearPendingAdmin();
            ClearPendingRegistration();

            string stamp = await _userManager.GetSecurityStampAsync(user);
            HttpContext.Session.SetString(PendingUserKey, user.Id);
            HttpContext.Session.SetString(PendingCustomerEmailKey, user.Email!);
            HttpContext.Session.SetString(PendingCustomerStampKey, stamp);
            HttpContext.Session.SetString(PendingExpiryKey,
                DateTime.UtcNow.AddMinutes(15).Ticks.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
        }

        // ==========================================
        // CUSTOMER SESSION - VALIDATE
        // ==========================================

        private async Task<ApplicationUser?> GetPendingCustomerAsync()
        {
            string? userId = HttpContext.Session.GetString(PendingUserKey);
            string? expiry = HttpContext.Session.GetString(PendingExpiryKey);
            string? email = HttpContext.Session.GetString(PendingCustomerEmailKey);
            string? stamp = HttpContext.Session.GetString(PendingCustomerStampKey);

            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(stamp) ||
                !long.TryParse(expiry, out long expiryTicks) ||
                DateTime.UtcNow.Ticks >= expiryTicks)
            {
                ClearPendingRegistration();
                return null;
            }

            var user = await FindFreshUserAsync(userId);
            if (user == null ||
                !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(await _userManager.GetSecurityStampAsync(user), stamp, StringComparison.Ordinal) ||
                await _userManager.IsLockedOutAsync(user) ||
                !await _userManager.IsInRoleAsync(user, "Customer") ||
                await _userManager.IsInRoleAsync(user, "Admin") ||
                DateTime.UtcNow.Ticks >= expiryTicks)
            {
                ClearPendingRegistration();
                return null;
            }

            return user;
        }

        // Reload tracked users so Identity does not reuse stale account data.
        private async Task<ApplicationUser?> FindFreshUserAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return null;

            var entry = _context.Entry(user);
            await entry.ReloadAsync();
            return entry.State == EntityState.Detached ? null : user;
        }

        // ==========================================
        // CUSTOMER SESSION - CLEAR
        // ==========================================

        private void ClearPendingRegistration()
        {
            HttpContext.Session.Remove(PendingUserKey);

            HttpContext.Session.Remove(PendingExpiryKey);
            HttpContext.Session.Remove(PendingCustomerEmailKey);
            HttpContext.Session.Remove(PendingCustomerStampKey);
        }

        // ==========================================
        // CUSTOMER OTP VIEW HELPER
        // ==========================================

        private async Task<IActionResult> ShowOtpViewAsync(
            ApplicationUser user,
            VerifyOtpViewModel model)
        {
            ViewBag.ResendRemainingSeconds =
                await _otpService
                    .GetResendRemainingSecondsAsync(
                        user.Id,
                        OtpService.RegistrationPurpose);

            return View("VerifyOtp", model);
        }

        // ==========================================
        // ADMIN SESSION - CREATE
        // ==========================================

        private async Task SetPendingAdminAsync(
            ApplicationUser admin)
        {
            ClearPendingRegistration();
            ClearPendingAdmin();

            string securityStamp =
                await _userManager.GetSecurityStampAsync(admin);

            HttpContext.Session.SetString(
                PendingAdminUserKey,
                admin.Id);

            HttpContext.Session.SetString(
                PendingAdminEmailKey,
                admin.Email!);

            HttpContext.Session.SetString(
                PendingAdminStampKey,
                securityStamp);

            HttpContext.Session.SetString(
                PendingAdminExpiryKey,
                DateTime.UtcNow
                    .AddMinutes(15)
                    .Ticks
                    .ToString(
                        System.Globalization
                            .CultureInfo.InvariantCulture));
        }

        // ==========================================
        // ADMIN SESSION - VALIDATE
        // ==========================================

        private async Task<ApplicationUser?>
            GetPendingAdminAsync()
        {
            string? adminId =
                HttpContext.Session.GetString(
                    PendingAdminUserKey);

            string? expiryValue =
                HttpContext.Session.GetString(
                    PendingAdminExpiryKey);

            string? pendingStamp =
                HttpContext.Session.GetString(
                    PendingAdminStampKey);

            string? pendingEmail =
                HttpContext.Session.GetString(
                    PendingAdminEmailKey);

            // Validate session details and expiry
            if (string.IsNullOrWhiteSpace(adminId) ||
                string.IsNullOrWhiteSpace(pendingStamp) ||
                string.IsNullOrWhiteSpace(pendingEmail) ||
                !long.TryParse(
                    expiryValue,
                    out long expiryTicks) ||
                DateTime.UtcNow.Ticks >= expiryTicks)
            {
                ClearPendingAdmin();

                return null;
            }

            // Reload current Admin account
            var admin =
                await FindFreshUserAsync(adminId);

            if (admin == null)
            {
                ClearPendingAdmin();

                return null;
            }

            // Validate Admin role
            bool isAdmin =
                await _userManager.IsInRoleAsync(
                    admin,
                    "Admin");

            if (!isAdmin)
            {
                ClearPendingAdmin();

                return null;
            }

            // Reject locked Admin account
            if (await _userManager.IsLockedOutAsync(admin))
            {
                ClearPendingAdmin();

                return null;
            }

            // Validate email has not changed
            if (string.IsNullOrWhiteSpace(admin.Email) ||
                !string.Equals(
                    admin.Email,
                    pendingEmail,
                    StringComparison.OrdinalIgnoreCase))
            {
                ClearPendingAdmin();

                return null;
            }

            // Validate Security Stamp
            string currentStamp =
                await _userManager.GetSecurityStampAsync(admin);

            if (!string.Equals(
                pendingStamp,
                currentStamp,
                StringComparison.Ordinal))
            {
                ClearPendingAdmin();

                return null;
            }

            if (DateTime.UtcNow.Ticks >= expiryTicks)
            {
                ClearPendingAdmin();
                return null;
            }

            return admin;
        }

        // ==========================================
        // ADMIN SESSION - CLEAR
        // ==========================================

        private void ClearPendingAdmin()
        {
            HttpContext.Session.Remove(
                PendingAdminUserKey);

            HttpContext.Session.Remove(
                PendingAdminExpiryKey);

            HttpContext.Session.Remove(
                PendingAdminStampKey);

            HttpContext.Session.Remove(
                PendingAdminEmailKey);
        }

        // ==========================================
        // ADMIN OTP VIEW HELPER
        // ==========================================

        private async Task<IActionResult>
            ShowAdminOtpViewAsync(
                ApplicationUser admin,
                AdminVerifyOtpViewModel model)
        {
            ViewBag.ResendRemainingSeconds =
                await _otpService
                    .GetResendRemainingSecondsAsync(
                        admin.Id,
                        OtpService.AdminLoginPurpose);

            return View("AdminVerifyOtp", model);
        }
    }
}