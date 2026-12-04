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
    public IReadOnlyList<Product> GetProductsForAdmin(string? query = null) => Filter(products.GetAllIncludingInactive(), query, null);

    private static IReadOnlyList<Product> Filter(IEnumerable<Product> source, string? query, string? category) => source
        .Where(product => string.IsNullOrWhiteSpace(query) || product.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) || product.Code.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
        .Where(product => string.IsNullOrWhiteSpace(category) || string.Equals(product.Category, category.Trim(), StringComparison.OrdinalIgnoreCase))
        .ToArray();
}
