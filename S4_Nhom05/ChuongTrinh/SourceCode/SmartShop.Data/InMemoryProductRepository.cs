using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

// Mục đích: Kho sản phẩm giả lập; cấu hình hiện tại sử dụng SQL Server.
namespace SmartShop.Data;

public sealed class InMemoryProductRepository : IProductRepository
{
    private static readonly IReadOnlyList<Product> Products =
    [
        new("SP000031", "Tai nghe Sony WH-1000XM5", "Âm thanh", 7490000m, 8990000m, "https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=900&q=85", "BÁN CHẠY", "lavender", 18, "Chống ồn chủ động, Âm thanh Hi-Res và thời lượng pin đến 30 giờ."),
        new("SP000032", "Apple Watch Series 10", "Đồng hồ thông minh", 10990000m, null, "https://images.unsplash.com/photo-1434493789847-2f02dc6ca35d?auto=format&fit=crop&w=900&q=85", "MỚI", "mint", 12, "Thiết kế mỏng nhẹ, màn hình lớn và tính năng theo dõi sức khỏe."),
        new("SP000033", "Loa Marshall Emberton II", "Âm thanh", 4590000m, 5290000m, "https://images.unsplash.com/photo-1608043152269-423dbba4e7e1?auto=format&fit=crop&w=900&q=85", "GIẢM 13%", "peach", 9, "Âm thanh đặc trưng Marshall trong thiết kế nhỏ gọn, chống nước IP67."),
        new("SP000034", "Máy ảnh Fujifilm X100VI", "Máy ảnh", 42990000m, null, "https://images.unsplash.com/photo-1516035069371-29a1b244cc32?auto=format&fit=crop&w=900&q=85", "ĐẶT TRƯỚC", "blue", 4, "Cảm biến 40MP, chống rung 5 trục và thiết kế cổ điển."),
        new("SP000035", "Bàn phím cơ Keychron K2", "Phụ kiện", 2190000m, 2590000m, "https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=900&q=85", "GIẢM 15%", "cream", 26, "Bàn phím cơ không dây nhỏ gọn, tương thích macOS và Windows."),
        new("SP000036", "iPad Air 11 inch M3", "Máy tính bảng", 16990000m, null, "https://images.unsplash.com/photo-1544244015-0df4b3ffc6b0?auto=format&fit=crop&w=900&q=85", "MỚI", "sky", 15, "Chip M3 trong thiết kế mỏng nhẹ cho công việc và sáng tạo."),
        new("SP000037", "Chuột Logitech MX Master 3S", "Phụ kiện", 2490000m, 2990000m, "https://images.unsplash.com/photo-1527814050087-3793815479db?auto=format&fit=crop&w=900&q=85", "YÊU THÍCH", "sand", 31, "Cuộn MagSpeed chính xác, cảm biến 8K DPI và thao tác yên tĩnh."),
        new("SP000038", "Loa JBL Flip 6", "Âm thanh", 2690000m, null, "https://images.unsplash.com/photo-1608156639585-b3a032ef9689?auto=format&fit=crop&w=900&q=85", "CHÍNH HÃNG", "coral", 22, "Loa Bluetooth di động, chống bụi và chống nước IP67.")
    ];

    // Giải thích: Đọc danh sách sản phẩm từ nguồn dữ liệu hiện tại.
    public IReadOnlyList<Product> GetAll() => Products;
    public IReadOnlyList<Product> GetAllIncludingInactive() => Products;
}
