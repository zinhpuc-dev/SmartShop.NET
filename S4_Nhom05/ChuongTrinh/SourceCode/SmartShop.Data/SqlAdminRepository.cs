using System.Globalization;
using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

namespace SmartShop.Data;

public sealed class SqlAdminRepository(string connectionString) : IAdminRepository
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    public IReadOnlyList<string[]> GetCustomers() => ReadRows("""
        SELECT CustomerCode, FullName, Email, Status
        FROM dbo.Customers
        ORDER BY CustomerId DESC;
        """, reader => [reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)]);

    public IReadOnlyList<string[]> GetOrders() => ReadRows("""
        SELECT o.OrderCode, c.FullName, o.PaymentMethod, o.Status, o.OrderDate
        FROM dbo.Orders AS o
        INNER JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId
        ORDER BY o.OrderDate DESC, o.OrderId DESC;
        """, reader => [
            reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.GetDateTime(4).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
        ]);

    public IReadOnlyList<string[]> GetReceipts() => ReadRows("""
        SELECT r.ReceiptCode, s.SupplierName, r.ReceivedAt, r.Status,
               COALESCE(SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitCost), 0)
        FROM dbo.Receipts AS r
        INNER JOIN dbo.Suppliers AS s ON s.SupplierId = r.SupplierId
        LEFT JOIN dbo.ReceiptDetails AS d ON d.ReceiptId = r.ReceiptId
        GROUP BY r.ReceiptId, r.ReceiptCode, s.SupplierName, r.ReceivedAt, r.Status
        ORDER BY r.ReceivedAt DESC, r.ReceiptId DESC;
        """, reader => [
            reader.GetString(0), reader.GetString(1), reader.GetDateTime(2).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            FormatCurrency(reader.GetDecimal(4)), reader.GetString(3)
        ]);

    public IReadOnlyList<string[]> GetAdjustments() => ReadRows("""
        SELECT a.StockAdjustmentId, p.ProductName, a.StockBefore, a.CountedQuantity, a.QuantityChange, a.Reason
        FROM dbo.StockAdjustments AS a
        INNER JOIN dbo.Products AS p ON p.ProductId = a.ProductId
        ORDER BY a.CreatedAt DESC, a.StockAdjustmentId DESC;
        """, reader => [
            $"DC{reader.GetInt32(0):D5}", reader.GetString(1), reader.GetInt32(2).ToString(),
            reader.GetInt32(3).ToString(), reader.GetInt32(4) > 0 ? $"+{reader.GetInt32(4)}" : reader.GetInt32(4).ToString(), reader.GetString(5)
        ]);

    public int CountCustomers() => ExecuteCount("SELECT COUNT(*) FROM dbo.Customers;");

    public int CountPendingOrders() => ExecuteCount("SELECT COUNT(*) FROM dbo.Orders WHERE Status = N'Chờ duyệt';");

    public AdminReportTotals GetRevenue(DateOnly from, DateOnly to) => GetTotals("""
        SELECT COALESCE(SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitPrice), 0), COUNT(DISTINCT o.OrderId)
        FROM dbo.Orders AS o
        INNER JOIN dbo.OrderDetails AS d ON d.OrderId = o.OrderId
        WHERE o.Status = N'Hoàn thành' AND o.OrderDate >= @From AND o.OrderDate < @ToExclusive;
        """, from, to);

    public AdminReportTotals GetPurchaseCosts(DateOnly from, DateOnly to) => GetTotals("""
        SELECT COALESCE(SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitCost), 0), COUNT(DISTINCT r.ReceiptId)
        FROM dbo.Receipts AS r
        INNER JOIN dbo.ReceiptDetails AS d ON d.ReceiptId = r.ReceiptId
        WHERE r.Status = N'Hoàn thành' AND r.ReceivedAt >= @From AND r.ReceivedAt < @ToExclusive;
        """, from, to);

    private IReadOnlyList<string[]> ReadRows(string sql, Func<SqlDataReader, string[]> map)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();
        using var reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read()) rows.Add(map(reader));
        return rows;
    }

    private int ExecuteCount(string sql)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private AdminReportTotals GetTotals(string sql, DateOnly from, DateOnly to)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@From", System.Data.SqlDbType.Date).Value = from.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@ToExclusive", System.Data.SqlDbType.Date).Value = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        connection.Open();
        using var reader = command.ExecuteReader();
        reader.Read();
        return new AdminReportTotals(reader.GetDecimal(0), reader.GetInt32(1));
    }

    private static string FormatCurrency(decimal amount) => $"{amount.ToString("N0", VietnameseCulture)} ₫";
}
