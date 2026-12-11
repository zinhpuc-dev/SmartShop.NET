// Mục đích: Các kiểu dữ liệu trao đổi cho nghiệp vụ thương mại khách hàng.
namespace SmartShop.Business.Models;

public sealed record CustomerProfile(string FullName, string Phone, byte[] Version);

public sealed record CustomerAddress(int AddressId, string RecipientName, string Phone, string AddressLine, string? Ward, string District, string City, bool IsDefault);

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
    public decimal TinhThanhTien() => LineTotal;
}

public sealed record CheckoutRequest(
    Guid RequestKey,
    string RecipientName,
    string Phone,
    string AddressLine,
    string District,
    string City,
    string? Ward,
    string PaymentMethod,
    string? Note,
    int? AddressId = null,
    string? VoucherCode = null);

public sealed record CheckoutResult(bool Success, string? OrderCode, string? Error);
public sealed record VoucherQuote(bool IsValid, string Message, string? Code, decimal DiscountAmount, decimal Subtotal)
{
    public decimal Total => Math.Max(0, Subtotal - DiscountAmount);
}

public enum CustomerCancellationOutcome { Rejected, Cancelled, Requested }

public sealed record CustomerOrderLine(string ProductName, string ProductCode, string Image, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => UnitPrice * Quantity;
    public decimal TinhThanhTien() => LineTotal;
}

public sealed record CustomerOrder(
    string OrderCode,
    DateTime OrderDate,
    string Status,
    string PaymentMethod,
    string PaymentStatus,
    string RecipientName,
    string RecipientPhone,
    string ShippingAddress,
    DateTime? CancellationRequestedAt,
    string? VoucherCode,
    decimal DiscountAmount,
    IReadOnlyList<CustomerOrderLine> Items,
    string? BankTransactionCode = null,
    string? RefundReference = null)
{
    public decimal Total => Math.Max(0, Items.Sum(item => item.LineTotal) - DiscountAmount);
}
