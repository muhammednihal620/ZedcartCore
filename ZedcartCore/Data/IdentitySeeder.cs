
using Microsoft.AspNetCore.Identity;
using ZedcartCore.Models;

namespace ZedcartCore.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(
            IServiceProvider services)
        {
            var roleManager =
                services.GetRequiredService<RoleManager<IdentityRole>>();

            var userManager =
                services.GetRequiredService<UserManager<ApplicationUser>>();

            var configuration =
                services.GetRequiredService<IConfiguration>();

            // Create Roles
            string[] roles = ["Admin", "Customer"];

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var result = await roleManager.CreateAsync(
                        new IdentityRole(role));

                    if (!result.Succeeded)
                    {
                        throw new Exception(
                            string.Join(", ",
                            result.Errors.Select(e => e.Description)));
                    }
                }
            }

            // Read Admin Details from User Secrets
            string? adminEmail =
                configuration["AdminSettings:Email"];

            string? adminPassword =
                configuration["AdminSettings:Password"];

            if (string.IsNullOrWhiteSpace(adminEmail) ||
                string.IsNullOrWhiteSpace(adminPassword))
            {
                return;
            }

            // Check Existing Admin
            var adminUser =
                await userManager.FindByEmailAsync(adminEmail);

            // Create Admin Only If Not Exists
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    FullName = "ZEDCART Admin",
                    UserName = adminEmail,
                    Email = adminEmail
                };

                var result = await userManager.CreateAsync(
                    adminUser, adminPassword);

                if (!result.Succeeded)
                {
                    throw new Exception(
                        string.Join(", ",
                        result.Errors.Select(e => e.Description)));
                }

                var roleResult =
                    await userManager.AddToRoleAsync(
                        adminUser, "Admin");

                if (!roleResult.Succeeded)
                {
                    throw new Exception(
                        string.Join(", ",
                        roleResult.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
