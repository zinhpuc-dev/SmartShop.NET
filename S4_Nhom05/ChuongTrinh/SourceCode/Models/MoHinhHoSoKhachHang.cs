using System.ComponentModel.DataAnnotations;

// Mục đích: Model biểu mẫu cập nhật hồ sơ khách hàng.
namespace SmartShop.Web.Models;

public sealed class CustomerProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [Phone(ErrorMessage = "Số điện thoại chưa đúng định dạng.")]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    public string Version { get; set; } = string.Empty;
}
