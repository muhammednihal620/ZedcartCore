
using ZedcartCore.Data;
using ZedcartCore.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using QuestPDF.Infrastructure;
using ZedcartCore.Services;

var builder = WebApplication.CreateBuilder(args);

// QuestPDF License
QuestPDF.Settings.License = LicenseType.Community;

// Database Connection
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString(
            "DefaultConnection")));

// ASP.NET Core Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// ========================================
// ADMIN OTP CLAIM CONFIGURATION
// ========================================

const string adminOtpClaimType = "zedcart:admin_otp";
const string adminOtpClaimValue = "verified";

// Preserve Admin OTP Claim during Identity refresh
builder.Services.Configure<SecurityStampValidatorOptions>(
    options =>
    {
        options.OnRefreshingPrincipal = context =>
        {
            var currentPrincipal = context.CurrentPrincipal;
            var newPrincipal = context.NewPrincipal;

            if (currentPrincipal != null &&
                newPrincipal != null &&
                currentPrincipal.IsInRole("Admin") &&
                newPrincipal.IsInRole("Admin") &&
                currentPrincipal.HasClaim(
                    adminOtpClaimType,
                    adminOtpClaimValue))
            {
                if (newPrincipal.Identity is ClaimsIdentity identity &&
                    !newPrincipal.HasClaim(
                        adminOtpClaimType,
                        adminOtpClaimValue))
                {
                    identity.AddClaim(
                        new Claim(
                            adminOtpClaimType,
                            adminOtpClaimValue));
                }
            }

            return Task.CompletedTask;
        };
    });

// ========================================
// AUTHENTICATION COOKIE CONFIGURATION
// ========================================

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";

    options.AccessDeniedPath = "/Account/AccessDenied";

    options.Cookie.HttpOnly = true;

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.Always;

    options.Cookie.SameSite = SameSiteMode.Lax;

    var originalValidator =
        options.Events.OnValidatePrincipal;

    options.Events.OnValidatePrincipal = async context =>
    {
        // Reject Admin cookies without OTP Claim
        if (context.Principal?.IsInRole("Admin") == true &&
            !context.Principal.HasClaim(
                adminOtpClaimType,
                adminOtpClaimValue))
        {
            context.RejectPrincipal();

            await context.HttpContext.SignOutAsync(
                IdentityConstants.ApplicationScheme);

            return;
        }

        // Default Identity validation
        await originalValidator(context);

        // Validate again after principal refresh
        if (context.Principal?.IsInRole("Admin") == true &&
            !context.Principal.HasClaim(
                adminOtpClaimType,
                adminOtpClaimValue))
        {
            context.RejectPrincipal();

            await context.HttpContext.SignOutAsync(
                IdentityConstants.ApplicationScheme);
        }
    };
});

// ========================================
// ADMIN AUTHORIZATION POLICY
// ========================================

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
    {
        policy.RequireAuthenticatedUser();

        policy.RequireRole("Admin");

        policy.RequireClaim(
            adminOtpClaimType,
            adminOtpClaimValue);
    });
});

// ========================================
// GLOBAL EXCEPTION HANDLING - NEW
// ========================================

builder.Services.AddExceptionHandler<
    GlobalExceptionHandler>();

builder.Services.AddProblemDetails();

// MVC Services
builder.Services.AddControllersWithViews();

// Invoice Service
builder.Services.AddScoped<InvoiceService>();

// ========================================
// BREVO EMAIL SERVICE CONFIGURATION
// ========================================

builder.Services.AddHttpClient<EmailService>(client =>
{
    // Maximum API waiting time
    client.Timeout = TimeSpan.FromSeconds(15);
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false
    })
.RedactLoggedHeaders(new[] { "api-key" });

// OTP Service
builder.Services.AddScoped<OtpService>();

// ========================================
// SESSION CONFIGURATION
// ========================================

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(15);

    options.Cookie.Name = ".ZedcartCore.Session";

    options.Cookie.HttpOnly = true;

    options.Cookie.IsEssential = true;

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.Always;

    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ========================================

var app = builder.Build();

// Seed Admin and Customer Roles
using (var scope = app.Services.CreateScope())
{
    await IdentitySeeder.SeedAsync(
        scope.ServiceProvider);
}

// ========================================
// GLOBAL ERROR HANDLING - NEW
// ========================================

app.UseExceptionHandler();

// Production Security
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// HTTPS
app.UseHttpsRedirection();

// Static Files
app.UseStaticFiles();

// Routing
app.UseRouting();

// Enable Session
app.UseSession();

// Authentication
app.UseAuthentication();

// Authorization
app.UseAuthorization();

// Static Assets
app.MapStaticAssets();

// Default MVC Route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
