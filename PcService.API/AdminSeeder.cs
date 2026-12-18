
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API
{
    public static class AdminSeeder
    {
        public static async Task CreateAdminAsync(
            IServiceProvider services)
        {
            using var scope = services.CreateScope();

            var configuration = scope.ServiceProvider
                .GetRequiredService<IConfiguration>();

            // Bootstrap only when explicitly enabled.
            bool enabled = configuration.GetValue<bool>(
                "BootstrapAdmin:Enabled");

            if (!enabled)
            {
                Console.WriteLine(
                    "SuperAdmin bootstrap is disabled.");
                return;
            }

            int companyId = configuration.GetValue<int>(
                "BootstrapAdmin:CompanyId");

            string username =
                configuration["BootstrapAdmin:Username"]?.Trim()
                ?? string.Empty;

            string fullName =
                configuration["BootstrapAdmin:FullName"]?.Trim()
                ?? string.Empty;

            string email =
                configuration["BootstrapAdmin:Email"]?.Trim()
                ?? string.Empty;

            string password =
                configuration["BootstrapAdmin:Password"]
                ?? string.Empty;

            if (companyId <= 0 ||
                string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "BootstrapAdmin settings are incomplete. " +
                    "Check CompanyId, Username, FullName, Email, and Password.");
            }

            var factory = scope.ServiceProvider
                .GetRequiredService<ITenantDbContextFactory>();

            await using var db =
                await factory.CreateAsync(companyId);

            // Create all supported CRM roles if they do not exist.
            string[] roleNames =
            {
                "SuperAdmin",
                "Admin",
                "Manager",
                "Technician",
                "Staff"
            };

            foreach (string roleName in roleNames)
            {
                bool roleExists = await db.Roles
                    .AnyAsync(r => r.RoleName == roleName);

                if (!roleExists)
                {
                    db.Roles.Add(new Role
                    {
                        RoleName = roleName
                    });
                }
            }

            await db.SaveChangesAsync();

            // Do not overwrite an existing account.
            string normalizedUsername = username.ToLowerInvariant();

            bool userExists = await db.Users
                .AnyAsync(u =>
                    u.Username.ToLower() == normalizedUsername);

            if (userExists)
            {
                Console.WriteLine(
                    "Bootstrap user already exists. No changes made.");
                return;
            }

            var superAdminRole = await db.Roles
                .SingleAsync(r => r.RoleName == "SuperAdmin");

            var superAdmin = new User
            {
                FullName = fullName,
                Username = normalizedUsername,
                Email = email,
                RoleId = superAdminRole.RoleId,
                BranchId = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var passwordHasher = new PasswordHasher<User>();

            superAdmin.PasswordHash =
                passwordHasher.HashPassword(
                    superAdmin,
                    password);

            db.Users.Add(superAdmin);

            await db.SaveChangesAsync();

            Console.WriteLine(
                $"SuperAdmin account created for Company ID {companyId}.");
        }
    }
}
