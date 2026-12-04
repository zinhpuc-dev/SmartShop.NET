// Mục đích: Thông tin sản phẩm hiển thị trong danh mục và trang chi tiết.
namespace SmartShop.Business.Models;

public sealed record Product(
    string Code,
    string Name,
    string Category,
    decimal Price,
    decimal? OriginalPrice,
    string Image,
    string Badge,
    string Tone,
    int Stock,
    string Description)
{
    public decimal? ListPrice { get; init; }
    public bool IsActive { get; init; } = true;

    // UC14.4 / SD14d: xóa mềm chỉ thay đổi trạng thái bán, không xóa dữ liệu.
    public bool CoTheBan() => IsActive;
}
