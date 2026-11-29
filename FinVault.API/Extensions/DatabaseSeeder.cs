
using FinVault.Application.Interfaces.Services;
using FinVault.Domain.Entities;
using FinVault.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace FinVault.API.Extensions;

public static class DatabaseSeeder
{
    public static async Task SeedAdministratorAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var password = configuration["InitialAdmin:Password"];
        var resetPassword = configuration.GetValue<bool>("InitialAdmin:ResetPassword");

        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("InitialAdmin:Password is missing.");

        using var scope = services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<FinVaultDbContext>();
        var passwordService = scope.ServiceProvider.GetRequiredService<IPasswordHashService>();

        var role = await dbContext.Roles
            .SingleOrDefaultAsync(x => x.Name == "Administrator");

        if (role == null)
        {
            role = new Role
            {
                Name = "Administrator",
                Description = "System Administrator",
                IsSystemRole = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            dbContext.Roles.Add(role);
            await dbContext.SaveChangesAsync();
        }
        else
        {
            role.IsActive = true;
        }

        var user = await dbContext.Users
            .SingleOrDefaultAsync(x => x.Username == "demo_user_25");

        if (user == null)
            throw new InvalidOperationException("demo_user_25 was not found.");

        var needsSetup =
            user.RoleId != role.RoleId ||
            user.UserType != "Admin" ||
            !user.IsActive ||
            string.IsNullOrWhiteSpace(user.PasswordHash) ||
            user.PasswordHash.StartsWith("UserPass");

        if (needsSetup || resetPassword)
        {
            user.RoleId = role.RoleId;
            user.Role = role;
            user.UserType = "Admin";
            user.IsActive = true;
            user.IsEmailVerified = true;
            user.IsPhoneVerified = true;
            user.IsTwoFactorEnabled = false;
            user.TwoFactorSecretEncrypted = null;
            user.FailedLoginAttempts = 0;
            user.LockoutEndAt = null;
            user.PasswordHash = passwordService.HashPassword(user, password);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.UpdatedAt = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync();
    }
}
