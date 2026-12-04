using System.ComponentModel.DataAnnotations;

// Mục đích: Model email yêu cầu khôi phục mật khẩu.
namespace SmartShop.Web.Models;

public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email chưa đúng định dạng.")]
    public string Email { get; set; } = string.Empty;
}
