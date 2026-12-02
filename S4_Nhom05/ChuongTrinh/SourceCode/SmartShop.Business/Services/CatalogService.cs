using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

namespace SmartShop.Business.Services;

public sealed class CatalogService(IProductRepository products)
{
    public IReadOnlyList<Product> GetProducts(string? query = null, string? category = null)
    {
        IEnumerable<Product> result = products.GetAll();
        if (!string.IsNullOrWhiteSpace(query))
            result = result.Where(p => p.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(category))
            result = result.Where(p => p.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
        return result.ToList();
    }

    public Product? GetProduct(string code) => products.GetAll().FirstOrDefault(p => p.Code == code);
}
