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
    public decimal TinhThanhTien() => LineTotal;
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
    public decimal TinhThanhTien() => LineTotal;
}

public sealed record CustomerOrder(
    string OrderCode,
    DateTime OrderDate,
    string Status,
    string PaymentMethod,
    string PaymentStatus,
    IReadOnlyList<CustomerOrderLine> Items,
    bool CancellationRequested = false)
{
    public decimal Total => Items.Sum(item => item.LineTotal);
    public decimal TinhTongTien() => Math.Max(0, Items.Sum(item => item.TinhThanhTien()));
    public bool CoTheHuy() => Status == "Chờ duyệt" && PaymentStatus == "Chưa thu";
}

public sealed class ShoppingCart
{
    private readonly List<ShoppingCartLine> _items = [];

    public IReadOnlyList<ShoppingCartLine> Items => _items;

    public void ThemSanPham(ShoppingCartLine product, int quantity)
    {
        if (!product.IsAvailable) throw new InvalidOperationException("Sản phẩm không còn được bán.");
        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
        var index = _items.FindIndex(item => item.ProductCode == product.ProductCode);
        if (index < 0) _items.Add(product with { Quantity = quantity });
        else CapNhatSoLuong(product, _items[index].Quantity + quantity);
    }

    public void CapNhatSoLuong(ShoppingCartLine product, int quantity)
    {
        if (quantity < 1 || quantity > product.StockQuantity) throw new ArgumentOutOfRangeException(nameof(quantity));
        var index = _items.FindIndex(item => item.ProductCode == product.ProductCode);
        if (index < 0) throw new InvalidOperationException("Sản phẩm chưa có trong giỏ.");
        _items[index] = product with { Quantity = quantity };
    }

    public void BoSanPham(string productCode) => _items.RemoveAll(item => item.ProductCode == productCode);

    public decimal TinhTamTinh() => _items.Sum(item => item.TinhThanhTien());
}

public sealed class InventoryStock(int quantity = 0)
{
    public int SoLuongTon { get; private set; } = quantity >= 0 ? quantity : throw new ArgumentOutOfRangeException(nameof(quantity));
    public bool KiemTraDuHang(int amount) => amount >= 0 && SoLuongTon >= amount;
    public void Xuat(int amount)
    {
        if (!KiemTraDuHang(amount)) throw new InvalidOperationException("Tồn kho không đủ.");
        SoLuongTon -= amount;
    }
    public void NhanLai(int amount) => Nhap(amount);
    public void Nhap(int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        SoLuongTon += amount;
    }
    public void DieuChinh(int countedQuantity)
    {
        if (countedQuantity < 0) throw new ArgumentOutOfRangeException(nameof(countedQuantity));
        SoLuongTon = countedQuantity;
    }
}
