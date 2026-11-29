using IdentityMail.Web.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityMail.Web.Extensions;

public static class DataSeeder
{
    // Creates only application roles. Never creates accounts with shared/default passwords
    // or inserts fabricated user messages into a real database.
    public static async Task SeedAsync(IServiceProvider serviceProvider, bool applyDevelopmentMigrations)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        if (applyDevelopmentMigrations)
        {
            var context = scope.ServiceProvider.GetRequiredService<IdentityMail.Web.Context.AppDbContext>();
            await context.Database.MigrateAsync();
        }

        string[] roleNames = { "Admin", "User" };
        foreach (var roleName in roleNames)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new AppRole { Name = roleName });
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Role '{roleName}' could not be created: {string.Join("; ", result.Errors.Select(x => x.Description))}");
                }
            }
        }
    }
}
