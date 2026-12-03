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
        int orders = DemDonHoanThanh(connection, from, to);
        int invoices = DemHoaDon(connection, from, to);
        decimal revenue = TinhDoanhThu(connection, from, to);
        int productsSold = DemSanPhamDaBan(connection, from, to);
        decimal receivingCost = TinhChiPhiNhapHang(connection, from, to);

        return new ThongKeBanHangDTO(from, to, orders, invoices, revenue, productsSold)
        {
            ReceivingCost = receivingCost
        };
    }

    private static int DemDonHoanThanh(MySqlConnection connection, DateTime from, DateTime to) =>
        Convert.ToInt32(DocGiaTri(connection,
            "SELECT COUNT(*) FROM DON_HANG WHERE TrangThai IN ('Hoàn thành','Đã giao') AND NgayLap>=@From AND NgayLap<@To", from, to));

    private static int DemHoaDon(MySqlConnection connection, DateTime from, DateTime to) =>
        Convert.ToInt32(DocGiaTri(connection,
            "SELECT COUNT(*) FROM HOA_DON h JOIN DON_HANG d ON d.MaDH=h.MaDH WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To", from, to));

    private static decimal TinhDoanhThu(MySqlConnection connection, DateTime from, DateTime to) =>
        Convert.ToDecimal(DocGiaTri(connection,
            "SELECT COALESCE(SUM(TongTien),0) FROM DON_HANG WHERE TrangThai IN ('Hoàn thành','Đã giao') AND NgayLap>=@From AND NgayLap<@To", from, to));

    private static int DemSanPhamDaBan(MySqlConnection connection, DateTime from, DateTime to) =>
        Convert.ToInt32(DocGiaTri(connection,
            "SELECT COALESCE(SUM(ct.SoLuongDat),0) FROM DON_HANG d JOIN CHI_TIET_DON_HANG ct ON ct.MaDH=d.MaDH WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To", from, to));

    private static decimal TinhChiPhiNhapHang(MySqlConnection connection, DateTime from, DateTime to) =>
        Convert.ToDecimal(DocGiaTri(connection,
            "SELECT COALESCE(SUM(ctn.ThanhTien),0) FROM PHIEU_NHAP pn JOIN CHI_TIET_PHIEU_NHAP ctn ON ctn.MaPN=pn.MaPN WHERE pn.NgayNhap>=@From AND pn.NgayNhap<@To", from, to));

    private static object? DocGiaTri(MySqlConnection connection, string query, DateTime from, DateTime to)
    {
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", from);
        command.Parameters.AddWithValue("@To", to);
        return command.ExecuteScalar();
    }
    public List<DoanhThuThangDTO> DoanhThuTheoThang(DateTime from, DateTime to)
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

    public List<XepHangNhanVienDTO> XepHangNhanVien(DateTime from, DateTime to)
    {
        List<XepHangNhanVienDTO> rows = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT n.MaNV AS Code,n.TenNV AS Name,COUNT(h.MaHoaDon) AS InvoiceCount," +
            "COALESCE(SUM(h.TongSoTienThanhToan),0) AS Revenue FROM NHAN_VIEN n " +
            "LEFT JOIN HOA_DON h ON h.MaNV=n.MaNV AND h.TrangThai='Đã thanh toán' " +
            "AND h.NgayLapHoaDon>=@From AND h.NgayLapHoaDon<@To " +
            "GROUP BY n.MaNV,n.TenNV ORDER BY Revenue DESC,InvoiceCount DESC,n.TenNV LIMIT 10";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", from);
        command.Parameters.AddWithValue("@To", to);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(new XepHangNhanVienDTO(
            rows.Count + 1, reader.GetString("Code").Trim(), reader.GetString("Name"),
            reader.GetInt32("InvoiceCount"), reader.GetDecimal("Revenue")));
        return rows;
    }

    public ThongKePhanTichDTO ThongKePhanTich(DateTime from, DateTime to) => new(
        TongTienTheoNhanVien(from, to), TongTienTheoKhachHang(from, to), TongTienTheoSanPham(from, to));

    public ThongKeKhachHangDTO ThongKeKhachHang(DateTime from, DateTime to)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        int totalCustomers = Convert.ToInt32(DocGiaTri(connection, "SELECT COUNT(*) FROM KHACH_HANG"));
        const string summaryQuery = "SELECT COUNT(DISTINCT d.MaKH) AS Buyers,COUNT(*) AS Orders," +
            "COALESCE(SUM(d.TongTien),0) AS Revenue FROM DON_HANG d " +
            "WHERE d.TrangThai IN ('Hoàn thành','Đã giao') AND d.NgayLap>=@From AND d.NgayLap<@To";
        using MySqlCommand summaryCommand = new(summaryQuery, connection);
        summaryCommand.Parameters.AddWithValue("@From", from);
        summaryCommand.Parameters.AddWithValue("@To", to);
        using MySqlDataReader summary = summaryCommand.ExecuteReader();
        summary.Read();
        int buyers = Convert.ToInt32(summary["Buyers"]);
        int orders = Convert.ToInt32(summary["Orders"]);
        decimal revenue = summary.GetDecimal("Revenue");
        summary.Close();

        const string rankingQuery = "SELECT k.MaKH AS Code,k.HoTen AS Name,COUNT(d.MaDH) AS OrderCount," +
            "COALESCE(SUM(d.TongTien),0) AS Revenue FROM KHACH_HANG k " +
            "JOIN DON_HANG d ON d.MaKH=k.MaKH AND d.TrangThai IN ('Hoàn thành','Đã giao') " +
            "AND d.NgayLap>=@From AND d.NgayLap<@To GROUP BY k.MaKH,k.HoTen " +
            "ORDER BY Revenue DESC,OrderCount DESC,k.MaKH LIMIT 10";
        using MySqlCommand rankingCommand = new(rankingQuery, connection);
        rankingCommand.Parameters.AddWithValue("@From", from);
        rankingCommand.Parameters.AddWithValue("@To", to);
        using MySqlDataReader ranking = rankingCommand.ExecuteReader();
        List<XepHangKhachHangDTO> rows = [];
        while (ranking.Read()) rows.Add(new XepHangKhachHangDTO(
            ranking.GetString("Code").Trim(), ranking.GetString("Name"),
            Convert.ToInt32(ranking["OrderCount"]), ranking.GetDecimal("Revenue")));
        return new ThongKeKhachHangDTO(totalCustomers, buyers, orders, revenue, rows);
    }

    private static object? DocGiaTri(MySqlConnection connection, string query)
    {
        using MySqlCommand command = new(query, connection);
        return command.ExecuteScalar();
    }

    private List<TongTienTheoDoiTuongDTO> TongTienTheoNhanVien(DateTime from, DateTime to)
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

    private List<TongTienTheoDoiTuongDTO> TongTienTheoKhachHang(DateTime from, DateTime to)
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

    private List<TongTienTheoDoiTuongDTO> TongTienTheoSanPham(DateTime from, DateTime to)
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

    private List<TongTienTheoDoiTuongDTO> DocBangTongHop(string query, DateTime from, DateTime to)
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
