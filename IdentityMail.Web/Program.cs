using IdentityMail.Web.Context;
using IdentityMail.Web.CustomValidation;
using IdentityMail.Web.Entities;
using IdentityMail.Web.Extensions;
using IdentityMail.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Integration tests use an isolated in-memory database and do not need production secrets.
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    var publicBaseUrl = builder.Configuration["PublicBaseUrl"];
    if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var publicUri) || publicUri.Scheme != Uri.UriSchemeHttps)
        throw new InvalidOperationException("Production requires an absolute HTTPS PublicBaseUrl.");

    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts == "*")
        throw new InvalidOperationException("Production requires an explicit AllowedHosts value.");

    var requiredEmailSettings = new[]
    {
        "EmailSettings:SmtpServer",
        "EmailSettings:Port",
        "EmailSettings:SenderName",
        "EmailSettings:SenderEmail",
        "EmailSettings:Password"
    };

    foreach (var setting in requiredEmailSettings)
    {
        if (string.IsNullOrWhiteSpace(builder.Configuration[setting]))
            throw new InvalidOperationException($"Production configuration is missing {setting}.");
    }

    if (!int.TryParse(builder.Configuration["EmailSettings:Port"], out var smtpPort) || smtpPort is < 1 or > 65535)
        throw new InvalidOperationException("EmailSettings:Port must be a valid TCP port.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
    options.UseSqlServer(connectionString);
});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

builder.Services.AddIdentity<AppUser, AppRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.SignIn.RequireConfirmedEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddErrorDescriber<CustomErrorDescriber>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Auth/Login";
    options.LogoutPath = "/Auth/Logout";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.Cookie.Name = "IdentityMailCookie";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.Events.OnValidatePrincipal = async context =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);

        if (context.Principal?.Identity?.IsAuthenticated != true)
            return;

        var userId = context.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);

        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("uploads", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; " +
        "img-src 'self' data: https:; style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "font-src 'self' data: https://cdn.jsdelivr.net; " +
        "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "upgrade-insecure-requests";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Message}/{action=Inbox}/{id?}");

await DataSeeder.SeedAsync(app.Services, app.Environment.IsDevelopment());

if (args.Any(arg => string.Equals(arg, "--create-admin", StringComparison.Ordinal)))
{
    await ProvisionFirstAdminAsync(app.Services);
    return;
}

app.Run();

static async Task ProvisionFirstAdminAsync(IServiceProvider services)
{
    var email = Environment.GetEnvironmentVariable("ULAK_ADMIN_EMAIL");
    var password = Environment.GetEnvironmentVariable("ULAK_ADMIN_PASSWORD");
    if (string.IsNullOrWhiteSpace(email) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
        throw new InvalidOperationException("ULAK_ADMIN_EMAIL must contain a valid email address.");
    if (string.IsNullOrWhiteSpace(password) || password.Length < 16)
        throw new InvalidOperationException("ULAK_ADMIN_PASSWORD must contain at least 16 characters and satisfy the configured Identity password policy.");

    using var scope = services.CreateScope();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

    if (await userManager.FindByEmailAsync(email) is not null)
        throw new InvalidOperationException("An account with this email already exists. No changes were made.");

    if (!await roleManager.RoleExistsAsync("Admin"))
        throw new InvalidOperationException("Admin role is missing. Ensure database migrations and role initialization have completed.");

    var user = new AppUser
    {
        FirstName = "System",
        LastName = "Administrator",
        Email = email,
        UserName = email,
        EmailConfirmed = true,
        IsActive = true
    };

    var createResult = await userManager.CreateAsync(user, password);
    if (!createResult.Succeeded)
        throw new InvalidOperationException("Admin creation failed: " + string.Join("; ", createResult.Errors.Select(error => error.Description)));

    var roleResult = await userManager.AddToRoleAsync(user, "Admin");
    if (!roleResult.Succeeded)
    {
        await userManager.DeleteAsync(user);
        throw new InvalidOperationException("Admin role assignment failed: " + string.Join("; ", roleResult.Errors.Select(error => error.Description)));
    }

    Console.WriteLine($"Administrator account created for {email}. Remove ULAK_ADMIN_PASSWORD from the environment now.");
}

public partial class Program { }
