using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartShop.Business.Models;

// Mục đích: Model nhận dữ liệu biểu mẫu và danh sách địa chỉ khách hàng.
namespace SmartShop.Web.Models;

public sealed class AddressBookViewModel
{
    public int AddressId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập người nhận.")]
    [StringLength(120)]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [Phone(ErrorMessage = "Số điện thoại chưa đúng định dạng.")]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ.")]
    [StringLength(250)]
    public string AddressLine { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Ward { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập quận hoặc huyện.")]
    [StringLength(100)]
    public string District { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tỉnh hoặc thành phố.")]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    [BindNever]
    public IReadOnlyList<CustomerAddress> Addresses { get; set; } = [];
}
