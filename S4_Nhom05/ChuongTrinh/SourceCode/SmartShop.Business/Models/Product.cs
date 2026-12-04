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
}
