namespace SmartShop.Business.Models;

public sealed record CustomerProfile(string FullName, string Phone);

public sealed record ShoppingCartLine(
    string ProductCode,
    string ProductName,
    string Category,
    string Image,
    decimal UnitPrice,
    int Quantity,
    int StockQuantity,
    bool IsAvailable)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

public sealed record CheckoutRequest(
    string RecipientName,
    string Phone,
    string AddressLine,
    string District,
    string City,
    string? Ward,
    string PaymentMethod,
    string? Note);

public sealed record CheckoutResult(bool Success, string? OrderCode, string? Error);

public sealed record CustomerOrderLine(string ProductName, string ProductCode, string Image, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

public sealed record CustomerOrder(
    string OrderCode,
    DateTime OrderDate,
    string Status,
    string PaymentMethod,
    string PaymentStatus,
    IReadOnlyList<CustomerOrderLine> Items)
{
    public decimal Total => Items.Sum(item => item.LineTotal);
}
