using IdentityMail.Web.Entities;
using IdentityMail.Web.Helpers;
using IdentityMail.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SkiaSharp;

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
    public async Task<IActionResult> Index(ProfileEditViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        if (!ModelState.IsValid) return View(model);

        if (model.ProfileImage != null && model.ProfileImage.Length > 0)
        {
            if (!FileUploadValidator.IsAllowedImage(model.ProfileImage) ||
                !await FileUploadValidator.IsAllowedAttachmentAsync(model.ProfileImage))
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Yalnızca JPG, PNG, GIF veya WEBP formatında, en fazla 5MB boyutunda bir görsel yükleyebilirsiniz.");
                return View(model);
            }

            await using var uploadStream = model.ProfileImage.OpenReadStream();
            using var imageBuffer = new MemoryStream();
            await uploadStream.CopyToAsync(imageBuffer);
            var imageBytes = imageBuffer.ToArray();

            using var imageData = SKData.CreateCopy(imageBytes);
            using var codec = SKCodec.Create(imageData);
            if (codec == null)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Yüklenen dosya geçerli bir görsel değil.");
                return View(model);
            }

            var imageInfo = codec.Info;
            if (imageInfo.Width <= 0 || imageInfo.Height <= 0 ||
                imageInfo.Width > 4096 || imageInfo.Height > 4096 ||
                (long)imageInfo.Width * imageInfo.Height > 20_000_000)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Görsel boyutları izin verilen sınırı aşıyor.");
                return View(model);
            }

            using var decoded = SKBitmap.Decode(codec);
            if (decoded == null)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Yüklenen dosya çözümlenemedi.");
                return View(model);
            }

            var ext = Path.GetExtension(model.ProfileImage.FileName);
            var fileName = $"{Guid.NewGuid()}{ext}";
            var uploadPath = Path.Combine(_env.WebRootPath, "uploads", "profiles");

            Directory.CreateDirectory(uploadPath);
            var filePath = Path.Combine(uploadPath, fileName);

            await System.IO.File.WriteAllBytesAsync(filePath, imageBytes);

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
