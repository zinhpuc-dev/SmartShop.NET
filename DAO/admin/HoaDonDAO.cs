using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class HoaDonDAO(string connectionString) : IHoaDonDAO
{
    public List<HoaDonDTO> DocHoaDon()
    {
        List<HoaDonDTO> invoices = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT h.MaHoaDon,h.MaDH,h.MaNV,n.TenNV,h.NgayLapHoaDon,h.TongSoTienThanhToan,h.PhuongThucThanhToan,h.TrangThai," +
            "ct.MaSP,p.TenSP,ct.SoLuongDat,ct.DonGia,ct.DonGiaThucTe,ct.ThanhTien " +
            "FROM HOA_DON h JOIN NHAN_VIEN n ON n.MaNV=h.MaNV " +
            "LEFT JOIN CHI_TIET_DON_HANG ct ON ct.MaDH=h.MaDH LEFT JOIN SAN_PHAM p ON p.MaSP=ct.MaSP " +
            "ORDER BY h.NgayLapHoaDon DESC,h.MaHoaDon,ct.MaSP";
        using MySqlCommand command = new(query, connection);
        using MySqlDataReader reader = command.ExecuteReader();
        Dictionary<string, HoaDonDTO> byCode = [];
        while (reader.Read())
        {
            string code = reader.GetString("MaHoaDon").Trim();
            if (!byCode.TryGetValue(code, out HoaDonDTO? invoice))
            {
                invoice = new HoaDonDTO(code, reader.GetString("MaDH").Trim(), reader.GetString("MaNV").Trim(), reader.GetString("TenNV"),
                    reader.GetDateTime("NgayLapHoaDon"), reader.GetDecimal("TongSoTienThanhToan"), reader.GetString("PhuongThucThanhToan"),
                    reader.GetString("TrangThai"), []);
                byCode.Add(code, invoice);
                invoices.Add(invoice);
            }
            if (!reader.IsDBNull(reader.GetOrdinal("MaSP")))
                invoice.Lines.Add(new ChiTietDonHangAdminDTO(reader.GetString("MaSP").Trim(), reader.GetString("TenSP"),
                    reader.GetInt32("SoLuongDat"), reader.GetDecimal("DonGia"), reader.GetDecimal("DonGiaThucTe"), reader.GetDecimal("ThanhTien")));
        }
        return invoices;
    }
    public void LapHoaDon(string orderCode, string employeeCode, string paymentMethod)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        decimal total;
        using (MySqlCommand order = new("SELECT TongTien,TrangThai FROM DON_HANG WHERE MaDH=@Order FOR UPDATE", connection, transaction))
        {
            order.Parameters.AddWithValue("@Order", orderCode);
            using MySqlDataReader reader = order.ExecuteReader();
            if (!reader.Read()) throw new InvalidOperationException("Không tìm thấy đơn hàng.");
            if (reader.GetString("TrangThai") is not ("Đã giao" or "Hoàn thành"))
                throw new InvalidOperationException("Chỉ lập hóa đơn cho đơn hàng đã giao hoặc hoàn thành.");
            total = reader.GetDecimal("TongTien");
        }
        using (MySqlCommand detail = new("SELECT COUNT(*),COALESCE(SUM(ThanhTien),0) FROM CHI_TIET_DON_HANG WHERE MaDH=@Order", connection, transaction))
        {
            detail.Parameters.AddWithValue("@Order", orderCode);
            using MySqlDataReader reader = detail.ExecuteReader();
            reader.Read();
            if (reader.GetInt32(0) == 0 || total <= 0 || total != reader.GetDecimal(1))
                throw new InvalidOperationException("Tổng tiền đơn hàng không khớp chi tiết; cần đối chiếu trước khi lập hóa đơn.");
        }
        using MySqlCommand insert = new("INSERT INTO HOA_DON (MaHoaDon,MaDH,MaNV,NgayLapHoaDon,TongSoTienThanhToan,PhuongThucThanhToan,TrangThai) " +
            "VALUES (@Code,@Order,@Employee,@Date,@Total,@Method,'Chờ thanh toán')", connection, transaction);
        insert.Parameters.AddWithValue("@Code", "HD" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant());
        insert.Parameters.AddWithValue("@Order", orderCode);
        insert.Parameters.AddWithValue("@Employee", employeeCode);
        insert.Parameters.AddWithValue("@Date", DateTime.Now);
        insert.Parameters.AddWithValue("@Total", total);
        insert.Parameters.AddWithValue("@Method", paymentMethod);
        insert.ExecuteNonQuery();
        transaction.Commit();
    }
    public void SuaHoaDon(string invoiceCode, string employeeCode, string paymentMethod)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        KiemTraChoThanhToan(invoiceCode, connection, transaction);
        using MySqlCommand command = new("UPDATE HOA_DON SET MaNV=@Employee,PhuongThucThanhToan=@Method WHERE MaHoaDon=@Code", connection, transaction);
        command.Parameters.AddWithValue("@Employee", employeeCode);
        command.Parameters.AddWithValue("@Method", paymentMethod);
        command.Parameters.AddWithValue("@Code", invoiceCode);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void XoaHoaDon(string invoiceCode)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        KiemTraChoThanhToan(invoiceCode, connection, transaction);
        using MySqlCommand details = new("DELETE FROM HOA_DON_KHUYEN_MAI WHERE MaHoaDon=@Code", connection, transaction);
        details.Parameters.AddWithValue("@Code", invoiceCode);
        details.ExecuteNonQuery();
        using MySqlCommand command = new("DELETE FROM HOA_DON WHERE MaHoaDon=@Code", connection, transaction);
        command.Parameters.AddWithValue("@Code", invoiceCode);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private static void KiemTraChoThanhToan(string invoiceCode, MySqlConnection connection, MySqlTransaction transaction)
    {
        using MySqlCommand command = new("SELECT TrangThai FROM HOA_DON WHERE MaHoaDon=@Code FOR UPDATE", connection, transaction);
        command.Parameters.AddWithValue("@Code", invoiceCode);
        string? status = command.ExecuteScalar() as string;
        if (status is null) throw new InvalidOperationException("Không tìm thấy hóa đơn.");
        if (status != "Chờ thanh toán") throw new InvalidOperationException("Chỉ được sửa hoặc xóa hóa đơn đang chờ thanh toán.");
    }
    public void DanhDauDaThanhToan(string invoiceCode)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        try
        {
            using MySqlCommand select = new("SELECT TrangThai FROM HOA_DON WHERE MaHoaDon=@Code FOR UPDATE", connection, transaction);
            select.Parameters.AddWithValue("@Code", invoiceCode);
            string? status = select.ExecuteScalar() as string;
            if (status is null) throw new InvalidOperationException("Không tìm thấy hóa đơn.");
            if (status == "Đã thanh toán") { transaction.Commit(); return; }
            if (status != "Chờ thanh toán") throw new InvalidOperationException("Hóa đơn không ở trạng thái chờ thanh toán.");
            using MySqlCommand update = new("UPDATE HOA_DON SET TrangThai='Đã thanh toán' WHERE MaHoaDon=@Code", connection, transaction);
            update.Parameters.AddWithValue("@Code", invoiceCode);
            update.ExecuteNonQuery();
            transaction.Commit();
        }
        catch { transaction.Rollback(); throw; }
    }
}
