using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class ThongKeDAO(string connectionString) : IThongKeDAO
{
    public ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT " +
            "(SELECT COUNT(*) FROM DON_HANG d WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To) AS OrderCount," +
            "(SELECT COUNT(*) FROM HOA_DON h JOIN DON_HANG d ON d.MaDH=h.MaDH WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To) AS InvoiceCount," +
            "(SELECT COALESCE(SUM(d.TongTien),0) FROM DON_HANG d WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To) AS Revenue," +
            "(SELECT COALESCE(SUM(ct.SoLuongDat),0) FROM DON_HANG d JOIN CHI_TIET_DON_HANG ct ON ct.MaDH=d.MaDH WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To) AS ProductsSold," +
            "(SELECT COALESCE(SUM(ctn.ThanhTien),0) FROM PHIEU_NHAP pn JOIN CHI_TIET_PHIEU_NHAP ctn ON ctn.MaPN=pn.MaPN WHERE pn.NgayNhap>=@From AND pn.NgayNhap<@To) AS ReceivingCost";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", from);
        command.Parameters.AddWithValue("@To", to);
        using MySqlDataReader reader = command.ExecuteReader();
        reader.Read();
        return new ThongKeBanHangDTO(from, to, reader.GetInt32("OrderCount"), reader.GetInt32("InvoiceCount"), reader.GetDecimal("Revenue"), reader.GetInt32("ProductsSold"))
        {
            ReceivingCost = reader.GetDecimal("ReceivingCost")
        };
    }
    public IReadOnlyList<DoanhThuThangDTO> DoanhThuTheoThang(DateTime from, DateTime to)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT MONTH(d.NgayLap) AS MonthNumber, COALESCE(SUM(d.TongTien),0) AS Revenue " +
            "FROM DON_HANG d WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To " +
            "GROUP BY MONTH(d.NgayLap) ORDER BY MonthNumber";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", from);
        command.Parameters.AddWithValue("@To", to);
        using MySqlDataReader reader = command.ExecuteReader();
        List<DoanhThuThangDTO> result = [];
        while (reader.Read()) result.Add(new DoanhThuThangDTO(reader.GetInt32("MonthNumber"), reader.GetDecimal("Revenue")));
        return result;
    }

    public ThongKePhanTichDTO ThongKePhanTich(DateTime from, DateTime to) => new(
        TongTienTheoNhanVien(from, to), TongTienTheoKhachHang(from, to), TongTienTheoSanPham(from, to));

    private IReadOnlyList<TongTienTheoDoiTuongDTO> TongTienTheoNhanVien(DateTime from, DateTime to)
    {
        const string query = "SELECT n.MaNV AS Code,n.TenNV AS Name," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=1 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q1," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=2 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q2," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=3 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q3," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=4 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q4 " +
            "FROM NHAN_VIEN n LEFT JOIN HOA_DON h ON h.MaNV=n.MaNV AND h.NgayLapHoaDon>=@From AND h.NgayLapHoaDon<@To " +
            "AND h.TrangThai='Đã thanh toán' " +
            "GROUP BY n.MaNV,n.TenNV ORDER BY n.MaNV";
        return DocBangTongHop(query, from, to);
    }

    private IReadOnlyList<TongTienTheoDoiTuongDTO> TongTienTheoKhachHang(DateTime from, DateTime to)
    {
        const string query = "SELECT k.MaKH AS Code,k.HoTen AS Name," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=1 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q1," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=2 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q2," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=3 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q3," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=4 THEN h.TongSoTienThanhToan ELSE 0 END),0) AS Q4 " +
            "FROM KHACH_HANG k LEFT JOIN DON_HANG d ON d.MaKH=k.MaKH LEFT JOIN HOA_DON h ON h.MaDH=d.MaDH " +
            "AND h.NgayLapHoaDon>=@From AND h.NgayLapHoaDon<@To AND h.TrangThai='Đã thanh toán' " +
            "GROUP BY k.MaKH,k.HoTen ORDER BY k.MaKH";
        return DocBangTongHop(query, from, to);
    }

    private IReadOnlyList<TongTienTheoDoiTuongDTO> TongTienTheoSanPham(DateTime from, DateTime to)
    {
        const string query = "SELECT p.MaSP AS Code,p.TenSP AS Name," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=1 THEN ct.ThanhTien ELSE 0 END),0) AS Q1," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=2 THEN ct.ThanhTien ELSE 0 END),0) AS Q2," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=3 THEN ct.ThanhTien ELSE 0 END),0) AS Q3," +
            "COALESCE(SUM(CASE WHEN QUARTER(h.NgayLapHoaDon)=4 THEN ct.ThanhTien ELSE 0 END),0) AS Q4 " +
            "FROM SAN_PHAM p LEFT JOIN CHI_TIET_DON_HANG ct ON ct.MaSP=p.MaSP LEFT JOIN HOA_DON h ON h.MaDH=ct.MaDH " +
            "AND h.NgayLapHoaDon>=@From AND h.NgayLapHoaDon<@To AND h.TrangThai='Đã thanh toán' " +
            "GROUP BY p.MaSP,p.TenSP ORDER BY p.MaSP";
        return DocBangTongHop(query, from, to);
    }

    private IReadOnlyList<TongTienTheoDoiTuongDTO> DocBangTongHop(string query, DateTime from, DateTime to)
    {
        List<TongTienTheoDoiTuongDTO> rows = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", from);
        command.Parameters.AddWithValue("@To", to);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(new TongTienTheoDoiTuongDTO(
            reader.GetString("Code").Trim(), reader.GetString("Name"), reader.GetDecimal("Q1"),
            reader.GetDecimal("Q2"), reader.GetDecimal("Q3"), reader.GetDecimal("Q4")));
        return rows;
    }
}
