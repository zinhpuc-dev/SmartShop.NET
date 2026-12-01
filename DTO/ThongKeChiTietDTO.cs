namespace SmartShop.DTO;

public sealed record TongTienTheoDoiTuongDTO(string Code, string Name, decimal Q1, decimal Q2, decimal Q3, decimal Q4)
{
    public decimal Total => Q1 + Q2 + Q3 + Q4;
}

public sealed record ThongKePhanTichDTO(
    List<TongTienTheoDoiTuongDTO> Employees,
    List<TongTienTheoDoiTuongDTO> Customers,
    List<TongTienTheoDoiTuongDTO> Products);

public sealed record ThongKeKhachHangDTO(
    int TongSoKhachHang, int SoKhachMuaHang, int SoDonHoanThanh,
    decimal DoanhThu, List<XepHangKhachHangDTO> XepHang);

public sealed record XepHangKhachHangDTO(string Code, string Name, int OrderCount, decimal Revenue);
