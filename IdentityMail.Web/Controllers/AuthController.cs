using IdentityMail.Web.Entities;
using IdentityMail.Web.Models.ViewModels;
using IdentityMail.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.Encodings.Web;

namespace IdentityMail.Web.Controllers;

public class AuthController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;

    public AuthController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager, IEmailService emailService, IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Inbox", "Message");

        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null || !user.IsActive)
        {
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Inbox", "Message");
        }

        if (result.IsLockedOut)
            ModelState.AddModelError("", "Çok fazla başarısız deneme nedeniyle hesabınız geçici olarak kilitlendi. Lütfen daha sonra tekrar deneyin.");
        else
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");

        return View(model);
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Inbox", "Message");

        return View();
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (await _userManager.FindByEmailAsync(model.Email) is not null)
        {
            ModelState.AddModelError("Email", "Bu e-posta adresi ile zaten bir hesap oluşturulmuş.");
            return View(model);
        }

        var user = new AppUser
        {
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = model.Email,
            UserName = model.Email,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "User");
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            ModelState.AddModelError("", "Hesap oluşturulamadı. Lütfen daha sonra tekrar deneyin.");
            return View(model);
        }

        var emailSent = await SendConfirmationEmailAsync(user);
        TempData["Success"] = emailSent
            ? "Kayıt başarılı! Giriş yapmadan önce e-posta adresinizi doğrulamanız gerekiyor."
            : "Hesabınız oluşturuldu ancak doğrulama e-postası gönderilemedi. Giriş sayfasından doğrulama e-postasını yeniden isteyin.";

        return RedirectToAction("Login");
    }

    [HttpGet]
    public IActionResult ConfirmEmail(string userId, string token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            return RedirectToAction("Login");

        return View(new ConfirmEmailViewModel { UserId = userId, Token = token });
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user is null)
            return NotFound();

        var result = await _userManager.ConfirmEmailAsync(user, model.Token);
        return View("ConfirmEmailResult", result.Succeeded);
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResendConfirmation(ForgotPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user is not null && user.IsActive && !user.EmailConfirmed)
                await SendConfirmationEmailAsync(user);
        }

        TempData["Success"] = "Bu adres doğrulanmamış bir hesaba aitse doğrulama bağlantısı gönderildi.";
        return RedirectToAction("Login");
    }

    private async Task<bool> SendConfirmationEmailAsync(AppUser user)
    {
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmationUrl = BuildPublicUrl("ConfirmEmail", new { userId = user.Id, token });
        var safeUrl = HtmlEncoder.Default.Encode(confirmationUrl);

        return await _emailService.SendEmailAsync(
            user.Email!,
            "Ulak - Hesap Doğrulama",
            $"Hesabınızı doğrulamak için lütfen <a href='{safeUrl}'>buraya tıklayınız</a>.");
    }

    private string BuildPublicUrl(string action, object values)
    {
        var configuredBaseUrl = _configuration["PublicBaseUrl"];
        if (!Uri.TryCreate(configuredBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("PublicBaseUrl must be configured as an absolute HTTPS URL.");

        var relativeUrl = Url.Action(action, "Auth", values);
        if (string.IsNullOrWhiteSpace(relativeUrl))
            throw new InvalidOperationException("Could not generate the authentication URL.");

        return new Uri(baseUri, relativeUrl).ToString();
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user != null && user.IsActive)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetUrl = BuildPublicUrl("ResetPassword", new { token, email = user.Email });
            var safeResetUrl = HtmlEncoder.Default.Encode(resetUrl);

            await _emailService.SendEmailAsync(user.Email!, "Ulak - Şifre Sıfırlama Talebi",
                $"Şifrenizi sıfırlamak için lütfen <a href='{safeResetUrl}'>buraya tıklayın</a>.");
        }

        ViewBag.Message = "Bu e-posta adresine kayıtlı bir hesap varsa, şifre sıfırlama bağlantısı gönderildi.";
        return View();
    }

    [HttpGet]
    public IActionResult ResetPassword(string token, string email) =>
        View(new ResetPasswordViewModel { Token = token, Email = email });

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null) return RedirectToAction("Login");

        var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (result.Succeeded)
        {
            TempData["Success"] = "Şifreniz başarıyla güncellendi. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login");
    }

    public IActionResult AccessDenied() => View();
}
