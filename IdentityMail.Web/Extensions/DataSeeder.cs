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
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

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

        // Lock down accounts created by the previous public demo seeder.
        // Preserve their messages and history, but prevent their documented passwords from being used.
        string[] legacySeededEmails =
        {
            "admin@ulak.com",
            "ahmet.yilmaz0@ulak.com", "ayse.kaya1@ulak.com", "mehmet.demir2@ulak.com",
            "fatma.sahin3@ulak.com", "ali.celik4@ulak.com", "zeynep.yildiz5@ulak.com",
            "mustafa.yildirim6@ulak.com", "elif.ozturk7@ulak.com", "huseyin.aydin8@ulak.com",
            "emine.ozdemir9@ulak.com", "hasan.arslan10@ulak.com", "hatice.dogan11@ulak.com",
            "ibrahim.kilic12@ulak.com", "meryem.aslan13@ulak.com", "yusuf.cetin14@ulak.com",
            "busra.yilmaz15@ulak.com", "omer.kaya16@ulak.com", "ceren.demir17@ulak.com"
        };

        foreach (var email in legacySeededEmails)
        {
            var legacyUser = await userManager.FindByEmailAsync(email);
            if (legacyUser is null)
                continue;

            var roles = await userManager.GetRolesAsync(legacyUser);
            var changed = legacyUser.IsActive || roles.Count > 0;
            if (!changed)
                continue;

            legacyUser.IsActive = false;
            var updateResult = await userManager.UpdateAsync(legacyUser);
            if (!updateResult.Succeeded)
                throw new InvalidOperationException($"Could not disable legacy demo account {email}.");

            if (roles.Count > 0)
            {
                var removeRolesResult = await userManager.RemoveFromRolesAsync(legacyUser, roles);
                if (!removeRolesResult.Succeeded)
                    throw new InvalidOperationException($"Could not remove legacy roles for {email}.");
            }

            var stampResult = await userManager.UpdateSecurityStampAsync(legacyUser);
            if (!stampResult.Succeeded)
                throw new InvalidOperationException($"Could not revoke sessions for legacy demo account {email}.");
        }
    }
}
