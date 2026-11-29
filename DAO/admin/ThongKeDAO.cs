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
}
