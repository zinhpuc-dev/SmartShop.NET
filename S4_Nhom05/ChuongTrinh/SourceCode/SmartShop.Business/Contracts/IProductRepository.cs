using SmartShop.Business.Models;

namespace SmartShop.Business.Contracts;

public interface IProductRepository
{
    IReadOnlyList<Product> GetAll();
    IReadOnlyList<Product> GetAllIncludingInactive();
}
