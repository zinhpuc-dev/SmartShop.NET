using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class DonHangDAO(string connectionString) : IDonHangDAO
{
    public IReadOnlyList<KhoDTO> DocKho()
    {
        List<KhoDTO> warehouses = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand command = new("SELECT MaKho, TenKho FROM KHO ORDER BY MaKho", connection);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read()) warehouses.Add(new KhoDTO { Code = reader.GetString("MaKho").Trim(), Name = reader.GetString("TenKho") });
        return warehouses;
    }

    public IReadOnlyList<DonHangQuanTriDTO> DocDonHang()
    {
        List<DonHangQuanTriDTO> orders = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand schema = new("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='DON_HANG' AND COLUMN_NAME='MaKho'", connection);
        bool hasWarehouse = Convert.ToInt32(schema.ExecuteScalar()) == 1;
        string warehouseColumn = hasWarehouse ? "d.MaKho" : "NULL";
        string query = "SELECT d.MaDH,d.MaKH,k.HoTen,d.NgayLap,d.TrangThai,d.DiaChiGiaoHang,d.TongTien," + warehouseColumn + " AS MaKho," +
            "h.MaHoaDon,h.MaNV,n.TenNV FROM DON_HANG d JOIN KHACH_HANG k ON k.MaKH=d.MaKH " +
            "LEFT JOIN HOA_DON h ON h.MaDH=d.MaDH LEFT JOIN NHAN_VIEN n ON n.MaNV=h.MaNV ORDER BY d.NgayLap DESC,d.MaDH";
        using (MySqlCommand command = new(query, connection))
        using (MySqlDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                string code = reader.GetString("MaDH").Trim();
                orders.Add(new DonHangQuanTriDTO(code, reader.GetString("MaKH").Trim(), reader.GetString("HoTen"), reader.GetDateTime("NgayLap"),
                    reader.GetString("TrangThai"), reader.GetString("DiaChiGiaoHang"), reader.GetDecimal("TongTien"),
                    reader.IsDBNull(reader.GetOrdinal("MaKho")) ? null : reader.GetString("MaKho").Trim(),
                    reader.IsDBNull(reader.GetOrdinal("MaHoaDon")) ? null : reader.GetString("MaHoaDon").Trim(),
                    reader.IsDBNull(reader.GetOrdinal("MaNV")) ? null : reader.GetString("MaNV").Trim(),
                    reader.IsDBNull(reader.GetOrdinal("TenNV")) ? null : reader.GetString("TenNV"), []));
            }
        }
        for (int index = 0; index < orders.Count; index++)
        {
            DonHangQuanTriDTO order = orders[index];
            using MySqlCommand lines = new("SELECT ct.MaSP,p.TenSP,ct.SoLuongDat,ct.DonGia,ct.DonGiaThucTe,ct.ThanhTien FROM CHI_TIET_DON_HANG ct JOIN SAN_PHAM p ON p.MaSP=ct.MaSP WHERE ct.MaDH=@Code ORDER BY ct.MaSP", connection);
            lines.Parameters.AddWithValue("@Code", order.Code);
            using MySqlDataReader lineReader = lines.ExecuteReader();
            List<ChiTietDonHangQuanTriDTO> items = [];
            while (lineReader.Read()) items.Add(new ChiTietDonHangQuanTriDTO(lineReader.GetString("MaSP").Trim(), lineReader.GetString("TenSP"),
                lineReader.GetInt32("SoLuongDat"), lineReader.GetDecimal("DonGia"), lineReader.GetDecimal("DonGiaThucTe"), lineReader.GetDecimal("ThanhTien")));
            orders[index] = order with { Lines = items };
        }
        return orders;
    }

    public void CapNhatTrangThai(string orderCode, string status, string warehouseCode)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        try
        {
            bool hasWarehouseColumn;
            using (MySqlCommand schema = new("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='DON_HANG' AND COLUMN_NAME='MaKho'", connection, transaction))
                hasWarehouseColumn = Convert.ToInt32(schema.ExecuteScalar()) == 1;
            string selectSql = hasWarehouseColumn ? "SELECT TrangThai,MaKho FROM DON_HANG WHERE MaDH=@Code FOR UPDATE" : "SELECT TrangThai,NULL AS MaKho FROM DON_HANG WHERE MaDH=@Code FOR UPDATE";
            string oldStatus;
            string? oldWarehouse;
            using (MySqlCommand select = new(selectSql, connection, transaction))
            {
                select.Parameters.AddWithValue("@Code", orderCode);
                using MySqlDataReader reader = select.ExecuteReader();
                if (!reader.Read()) throw new InvalidOperationException("Không tìm thấy đơn hàng.");
                oldStatus = reader.GetString("TrangThai").Trim();
                oldWarehouse = reader.IsDBNull(reader.GetOrdinal("MaKho")) ? null : reader.GetString("MaKho").Trim();
            }
            if (oldStatus == status) { transaction.Commit(); return; }
            bool dispatch = (status is "Đang giao" or "Đang giao hàng") && (oldStatus is "Đã duyệt" or "Đã xác nhận")
                || oldStatus == "Đang giao hàng" && (status is "Đã giao" or "Hoàn thành" or "Giao thất bại");
            bool returning = status == "Đã nhận hàng hoàn về" && oldStatus == "Giao thất bại";
            bool valid = oldStatus switch
            {
                "Chờ duyệt" or "Đang xử lý" or "Chờ xác nhận" => status is "Đã duyệt" or "Đã xác nhận" or "Đã hủy",
                "Đã duyệt" or "Đã xác nhận" => status is "Đang giao" or "Đang giao hàng" or "Đã hủy",
                "Đang giao" or "Đang giao hàng" => status is "Hoàn thành" or "Đã giao" or "Giao thất bại",
                "Giao thất bại" => returning,
                _ => false
            };
            if (!valid) throw new InvalidOperationException("Không thể chuyển sang trạng thái đã chọn từ trạng thái hiện tại.");
            string? selectedWarehouse = oldWarehouse ?? (string.IsNullOrWhiteSpace(warehouseCode) ? null : warehouseCode.Trim());
            if (dispatch || returning)
            {
                if (selectedWarehouse is null) throw new InvalidOperationException("Cần chọn kho để ghi nhận xuất giao hoặc hàng hoàn về.");
                List<(string Product, int Quantity)> lines = [];
                using (MySqlCommand detail = new("SELECT MaSP,SoLuongDat FROM CHI_TIET_DON_HANG WHERE MaDH=@Code ORDER BY MaSP FOR UPDATE", connection, transaction))
                {
                    detail.Parameters.AddWithValue("@Code", orderCode);
                    using MySqlDataReader reader = detail.ExecuteReader();
                    while (reader.Read()) lines.Add((reader.GetString("MaSP").Trim(), reader.GetInt32("SoLuongDat")));
                }
                if (lines.Count == 0) throw new InvalidOperationException("Đơn hàng chưa có sản phẩm.");
                foreach (var line in lines)
                {
                    if (line.Quantity <= 0) throw new InvalidOperationException("Số lượng sản phẩm trong đơn không hợp lệ.");
                    string stockSql = dispatch
                        ? "UPDATE TON_KHO SET SoLuongTon=SoLuongTon-@Quantity WHERE MaKho=@Warehouse AND MaSP=@Product AND SoLuongTon>=@Quantity"
                        : "INSERT INTO TON_KHO (MaKho,MaSP,SoLuongTon) VALUES (@Warehouse,@Product,@Quantity) ON DUPLICATE KEY UPDATE SoLuongTon=SoLuongTon+VALUES(SoLuongTon)";
                    using MySqlCommand stock = new(stockSql, connection, transaction);
                    stock.Parameters.AddWithValue("@Quantity", line.Quantity);
                    stock.Parameters.AddWithValue("@Warehouse", selectedWarehouse);
                    stock.Parameters.AddWithValue("@Product", line.Product);
                    if (stock.ExecuteNonQuery() != 1) throw new InvalidOperationException($"Kho {selectedWarehouse} không đủ tồn cho sản phẩm {line.Product}.");
                }
            }
            string updateSql = hasWarehouseColumn
                ? "UPDATE DON_HANG SET TrangThai=@Status,MaKho=COALESCE(MaKho,@Warehouse) WHERE MaDH=@Code"
                : "UPDATE DON_HANG SET TrangThai=@Status WHERE MaDH=@Code";
            using (MySqlCommand update = new(updateSql, connection, transaction))
            {
                update.Parameters.AddWithValue("@Status", status);
                update.Parameters.AddWithValue("@Warehouse", (object?)selectedWarehouse ?? DBNull.Value);
                update.Parameters.AddWithValue("@Code", orderCode);
                update.ExecuteNonQuery();
            }
            transaction.Commit();
        }
        catch { transaction.Rollback(); throw; }
    }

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
