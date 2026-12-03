using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class DonHangDAO(string connectionString) : IDonHangDAO
{
    public List<DonHangAdminDTO> DocDonHang()
    {
        List<DonHangAdminDTO> orders = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT d.MaDH,d.MaKH,k.HoTen,d.NgayLap,d.TrangThai,d.DiaChiGiaoHang,d.TongTien," +
            "h.MaHoaDon,h.MaNV,n.TenNV FROM DON_HANG d JOIN KHACH_HANG k ON k.MaKH=d.MaKH " +
            "LEFT JOIN HOA_DON h ON h.MaDH=d.MaDH LEFT JOIN NHAN_VIEN n ON n.MaNV=h.MaNV ORDER BY d.NgayLap DESC,d.MaDH";
        using MySqlCommand command = new(query, connection);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read())
            orders.Add(new DonHangAdminDTO(reader.GetString("MaDH").Trim(), reader.GetString("MaKH").Trim(), reader.GetString("HoTen"),
                reader.GetDateTime("NgayLap"), reader.GetString("TrangThai"), reader.GetString("DiaChiGiaoHang"), reader.GetDecimal("TongTien"),
                reader.IsDBNull(reader.GetOrdinal("MaHoaDon")) ? null : reader.GetString("MaHoaDon").Trim(),
                reader.IsDBNull(reader.GetOrdinal("MaNV")) ? null : reader.GetString("MaNV").Trim(),
                reader.IsDBNull(reader.GetOrdinal("TenNV")) ? null : reader.GetString("TenNV")));
        return orders;
    }

    public void CapNhatTrangThai(string orderCode, string status)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        try
        {
            string oldStatus;
            using (MySqlCommand command = new("SELECT TrangThai FROM DON_HANG WHERE MaDH=@Code FOR UPDATE", connection, transaction))
            {
                command.Parameters.AddWithValue("@Code", orderCode);
                oldStatus = command.ExecuteScalar() as string ?? throw new InvalidOperationException("Không tìm thấy đơn hàng.");
            }
            if (oldStatus == status) { transaction.Commit(); return; }

            bool dispatch = (status is "Đang giao" or "Đang giao hàng") && (oldStatus is "Đã duyệt" or "Đã xác nhận");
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
            if (dispatch) XuatTheoSanPham(orderCode, connection, transaction);
            if (returning) NhapHangHoan(orderCode, connection, transaction);

            using MySqlCommand update = new("UPDATE DON_HANG SET TrangThai=@Status WHERE MaDH=@Code", connection, transaction);
            update.Parameters.AddWithValue("@Status", status);
            update.Parameters.AddWithValue("@Code", orderCode);
            update.ExecuteNonQuery();
            transaction.Commit();
        }
        catch { transaction.Rollback(); throw; }
    }

    private static void XuatTheoSanPham(string orderCode, MySqlConnection connection, MySqlTransaction transaction)
    {
        List<(string Product, int Quantity)> lines = [];
        using (MySqlCommand command = new("SELECT MaSP,SoLuongDat FROM CHI_TIET_DON_HANG WHERE MaDH=@Code ORDER BY MaSP FOR UPDATE", connection, transaction))
        {
            command.Parameters.AddWithValue("@Code", orderCode);
            using MySqlDataReader reader = command.ExecuteReader();
            while (reader.Read()) lines.Add((reader.GetString("MaSP").Trim(), reader.GetInt32("SoLuongDat")));
        }
        if (lines.Count == 0) throw new InvalidOperationException("Đơn hàng chưa có sản phẩm.");

        foreach (var line in lines)
        {
            int remaining = line.Quantity;
            if (remaining <= 0) throw new InvalidOperationException("Số lượng sản phẩm trong đơn không hợp lệ.");
            using MySqlCommand stock = new("SELECT MaKho,SoLuongTon FROM TON_KHO WHERE MaSP=@Product AND SoLuongTon>0 ORDER BY MaKho FOR UPDATE", connection, transaction);
            stock.Parameters.AddWithValue("@Product", line.Product);
            using MySqlDataReader reader = stock.ExecuteReader();
            List<(string Warehouse, int Quantity)> allocation = [];
            while (reader.Read() && remaining > 0)
            {
                int quantity = Math.Min(remaining, reader.GetInt32("SoLuongTon"));
                allocation.Add((reader.GetString("MaKho").Trim(), quantity));
                remaining -= quantity;
            }
            reader.Close();
            if (remaining > 0) throw new InvalidOperationException($"Tổng tồn kho không đủ cho sản phẩm {line.Product}.");
            foreach (var item in allocation)
            {
                using MySqlCommand reduce = new("UPDATE TON_KHO SET SoLuongTon=SoLuongTon-@Quantity WHERE MaKho=@Warehouse AND MaSP=@Product", connection, transaction);
                reduce.Parameters.AddWithValue("@Quantity", item.Quantity);
                reduce.Parameters.AddWithValue("@Warehouse", item.Warehouse);
                reduce.Parameters.AddWithValue("@Product", line.Product);
                reduce.ExecuteNonQuery();
                using MySqlCommand save = new("INSERT INTO CHI_TIET_XUAT_KHO_DON_HANG (MaDH,MaSP,MaKho,SoLuong) VALUES (@Order,@Product,@Warehouse,@Quantity)", connection, transaction);
                save.Parameters.AddWithValue("@Order", orderCode);
                save.Parameters.AddWithValue("@Product", line.Product);
                save.Parameters.AddWithValue("@Warehouse", item.Warehouse);
                save.Parameters.AddWithValue("@Quantity", item.Quantity);
                save.ExecuteNonQuery();
            }
        }
    }

    private static void NhapHangHoan(string orderCode, MySqlConnection connection, MySqlTransaction transaction)
    {
        using MySqlCommand command = new("SELECT MaSP,MaKho,SoLuong FROM CHI_TIET_XUAT_KHO_DON_HANG WHERE MaDH=@Order ORDER BY MaSP,MaKho FOR UPDATE", connection, transaction);
        command.Parameters.AddWithValue("@Order", orderCode);
        using MySqlDataReader reader = command.ExecuteReader();
        List<(string Product, string Warehouse, int Quantity)> allocation = [];
        while (reader.Read()) allocation.Add((reader.GetString("MaSP").Trim(), reader.GetString("MaKho").Trim(), reader.GetInt32("SoLuong")));
        if (allocation.Count == 0) throw new InvalidOperationException("Chưa có dữ liệu kho xuất cho đơn hàng này.");
        reader.Close();
        foreach (var item in allocation)
        {
            using MySqlCommand restore = new("UPDATE TON_KHO SET SoLuongTon=SoLuongTon+@Quantity WHERE MaKho=@Warehouse AND MaSP=@Product", connection, transaction);
            restore.Parameters.AddWithValue("@Quantity", item.Quantity);
            restore.Parameters.AddWithValue("@Warehouse", item.Warehouse);
            restore.Parameters.AddWithValue("@Product", item.Product);
            restore.ExecuteNonQuery();
        }
    }
}
