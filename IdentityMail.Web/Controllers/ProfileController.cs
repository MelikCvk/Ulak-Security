using IdentityMail.Web.Entities;
using IdentityMail.Web.Helpers;
using IdentityMail.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IdentityMail.Web.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IWebHostEnvironment _env;

    public ProfileController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager, IWebHostEnvironment env)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _env = env;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        return View(new ProfileEditViewModel
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email ?? "",
            CurrentImageUrl = user.ProfileImageUrl
        });
    }

    [HttpPost]
    [EnableRateLimiting("uploads")]
    public async Task<IActionResult> Index(ProfileEditViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        if (!ModelState.IsValid) return View(model);

        if (model.ProfileImage != null && model.ProfileImage.Length > 0)
        {
            if (!FileUploadValidator.IsAllowedImage(model.ProfileImage))
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Yalnızca geçerli JPG, PNG veya GIF formatında, en fazla 5MB ve 4096x4096 piksel boyutunda görsel yükleyebilirsiniz.");
                return View(model);
            }

            var ext = Path.GetExtension(model.ProfileImage.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid()}{ext}";
            var uploadPath = Path.Combine(_env.WebRootPath, "uploads", "profiles");

            Directory.CreateDirectory(uploadPath);
            var filePath = Path.Combine(uploadPath, fileName);

            await using (var fileStream = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await model.ProfileImage.CopyToAsync(fileStream);
            }

            user.ProfileImageUrl = $"/uploads/profiles/{fileName}";
        }

        user.FirstName = model.FirstName;
        user.LastName = model.LastName;

        var result = await _userManager.UpdateAsync(user);
        if (result.Succeeded)
        {
            TempData["Success"] = "Profiliniz başarıyla güncellendi.";
            return RedirectToAction("Index");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);

        return View(model);
    }

    [HttpGet]
    public IActionResult ChangePassword() => View();

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (result.Succeeded)
        {
            await _signInManager.RefreshSignInAsync(user);
            TempData["Success"] = "Şifreniz başarıyla değiştirildi.";
            return RedirectToAction("Index");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);

        return View(model);
    }
}
