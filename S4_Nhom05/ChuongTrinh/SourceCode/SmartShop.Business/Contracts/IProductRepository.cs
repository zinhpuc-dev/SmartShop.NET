using SmartShop.Business.Models;

// Mục đích: Hợp đồng đọc danh mục sản phẩm.
namespace SmartShop.Business.Contracts;

public interface IProductRepository
{
    IReadOnlyList<Product> GetAll();
    IReadOnlyList<Product> GetAllIncludingInactive();
}
