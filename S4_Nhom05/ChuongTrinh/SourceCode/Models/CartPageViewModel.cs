using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartShop.Business.Models;

// Mục đích: Model cho giỏ hàng, thanh toán và lịch sử đơn hàng.
namespace SmartShop.Web.Models;

public sealed class CartPageViewModel
{
    public Guid RequestKey { get; set; }

    [BindNever]
    public IReadOnlyList<ShoppingCartLine> Items { get; set; } = [];

    [BindNever]
    public IReadOnlyList<CustomerAddress> Addresses { get; set; } = [];

    public int? SelectedAddressId { get; set; }

    [StringLength(50)]
    public string? VoucherCode { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên người nhận.")]
    [StringLength(120)]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [Phone(ErrorMessage = "Số điện thoại chưa đúng định dạng.")]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ nhận hàng.")]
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

    [Required]
    [RegularExpression("^(COD|Chuyển khoản)$", ErrorMessage = "Phương thức thanh toán không hợp lệ.")]
    public string PaymentMethod { get; set; } = "COD";

    [StringLength(500)]
    public string? Note { get; set; }

    public decimal Subtotal => Items.Sum(item => item.LineTotal);
}

public sealed class CustomerOrdersPageViewModel
{
    public IReadOnlyList<CustomerOrder> AllOrders { get; init; } = [];
    public string? StatusFilter { get; init; }
    public IReadOnlyList<CustomerOrder> Orders => AllOrders.Where(order => Matches(order.Status, StatusFilter)).ToArray();
    // Giải thích: Đếm số đơn phù hợp với trạng thái đang chọn.
    public int CountFor(string status) => AllOrders.Count(order => Matches(order.Status, status));

    // Giải thích: So khớp trạng thái đơn với bộ lọc.
    private static bool Matches(string orderStatus, string? filter) => filter switch
    {
        "Chờ duyệt" => orderStatus == "Chờ duyệt",
        "Đang giao" => orderStatus is "Đã duyệt" or "Đang giao",
        "Hoàn thành" => orderStatus == "Hoàn thành",
        "Đã hủy" => orderStatus is "Đã hủy" or "Giao thất bại",
        _ => true
    };
}
