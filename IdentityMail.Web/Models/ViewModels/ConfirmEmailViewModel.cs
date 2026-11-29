using System.ComponentModel.DataAnnotations;

namespace IdentityMail.Web.Models.ViewModels;

public class ConfirmEmailViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    public string Token { get; set; } = string.Empty;
}
