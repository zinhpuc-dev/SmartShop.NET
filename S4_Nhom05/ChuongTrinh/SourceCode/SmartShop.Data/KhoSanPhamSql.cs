using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

// Mục đích: Đọc danh mục sản phẩm từ SQL Server.
namespace SmartShop.Data;

public sealed class SqlProductRepository(string connectionString) : IProductRepository
{
    private const string ProductSql = """
        SELECT p.ProductCode, p.ProductName, c.CategoryName, p.ListPrice, p.SalePrice, p.StockQuantity,
               p.ImageUrl, p.Description, p.IsActive
        FROM dbo.Products AS p
        INNER JOIN dbo.Categories AS c ON c.CategoryId = p.CategoryId
        WHERE p.IsActive = 1 AND c.IsActive = 1
        ORDER BY p.ProductId DESC;
        """;

    private const string AllProductSql = """
        SELECT p.ProductCode, p.ProductName, c.CategoryName, p.ListPrice, p.SalePrice, p.StockQuantity,
               p.ImageUrl, p.Description, p.IsActive
        FROM dbo.Products AS p
        INNER JOIN dbo.Categories AS c ON c.CategoryId = p.CategoryId
        ORDER BY p.ProductId DESC;
        """;

    // Giải thích: Đọc danh sách sản phẩm từ nguồn dữ liệu hiện tại.
    public IReadOnlyList<Product> GetAll()
    {
        return ReadProducts(ProductSql);
    }

    public IReadOnlyList<Product> GetAllIncludingInactive() => ReadProducts(AllProductSql);

    private IReadOnlyList<Product> ReadProducts(string sql)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();

        using var reader = command.ExecuteReader();
        var products = new List<Product>();
        while (reader.Read())
        {
            var category = reader.GetString(2);
            var stock = reader.GetInt32(5);
            products.Add(new Product(
                reader.GetString(0).Trim(),
                reader.GetString(1),
                category,
                reader.GetDecimal(4),
                reader.GetDecimal(3) > reader.GetDecimal(4) ? reader.GetDecimal(3) : null,
                reader.IsDBNull(6) ? ImageFor(category) : reader.GetString(6),
                stock <= 5 ? "SẮP HẾT" : "SMARTSHOP",
                ToneFor(category),
                stock,
                reader.IsDBNull(7) ? "" : reader.GetString(7))
            { ListPrice = reader.GetDecimal(3), IsActive = reader.GetBoolean(8) });
        }

        return products;
    }

    // Giải thích: Chọn tông giao diện dựa trên sản phẩm.
    private static string ToneFor(string category) => category switch
    {
        "Âm thanh" => "lavender",
        "Điện thoại" => "coral",
        "Laptop" => "blue",
        "Phụ kiện" => "cream",
        "Tablet" => "sky",
        _ => "sand"
    };

    // Giải thích: Chọn ảnh mặc định khi sản phẩm chưa có ảnh riêng.
    private static string ImageFor(string category) => category switch
    {
        "Âm thanh" => "https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=900&q=85",
        "Điện thoại" => "https://images.unsplash.com/photo-1511707171634-5f897ff02aa9?auto=format&fit=crop&w=900&q=85",
        "Laptop" => "https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=900&q=85",
        "Phụ kiện" => "https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=900&q=85",
        "Tablet" => "https://images.unsplash.com/photo-1544244015-0df4b3ffc6b0?auto=format&fit=crop&w=900&q=85",
        _ => "https://images.unsplash.com/photo-1597872200969-2b65d56bd16b?auto=format&fit=crop&w=900&q=85"
    };
}
