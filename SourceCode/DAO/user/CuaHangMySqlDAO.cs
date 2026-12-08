using System.Collections;
using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class CuaHangMySqlDAO(string connectionString) : ICuaHangDAO
{
    private IReadOnlyList<SanPhamDTO>? catalog;

    public IReadOnlyList<SanPhamDTO> DocSanPham() => catalog ??= ReadProducts();

    private IReadOnlyList<SanPhamDTO> ReadProducts()
    {
        List<SanPhamDTO> products = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT p.MaSP,p.MaLoai,l.TenLoai,p.TenSP,p.MoTa,p.GiaNiemYet,p.GiaBan," +
            "CAST(GREATEST(COALESCE(SUM(t.SoLuongTon),0)-COALESCE(MAX(r.Reserved),0),0) AS SIGNED) AS Stock " +
            "FROM SAN_PHAM p JOIN LOAI_SAN_PHAM l ON l.MaLoai=p.MaLoai LEFT JOIN TON_KHO t ON t.MaSP=p.MaSP " +
            "LEFT JOIN (SELECT ct.MaSP,SUM(ct.SoLuongDat) AS Reserved FROM CHI_TIET_DON_HANG ct " +
            "JOIN DON_HANG d ON d.MaDH=ct.MaDH WHERE d.TrangThai IN ('Chờ duyệt','Đang xử lý','Chờ xác nhận','Đã xác nhận','Đã duyệt') GROUP BY ct.MaSP) r ON r.MaSP=p.MaSP " +
            "WHERE p.TrangThai=1 AND l.TrangThai=1 GROUP BY p.MaSP,p.MaLoai,l.TenLoai,p.TenSP,p.MoTa,p.GiaNiemYet,p.GiaBan ORDER BY p.MaSP";
        using MySqlCommand command = new(query, connection);
        using MySqlDataReader reader = command.ExecuteReader();
        int id = 1;
        while (reader.Read())
        {
            string code = reader.GetString("MaSP").Trim();
            string categoryCode = reader.GetString("MaLoai").Trim();
            string description = reader.IsDBNull(reader.GetOrdinal("MoTa")) ? string.Empty : reader.GetString("MoTa");
            products.Add(new SanPhamDTO(id++, reader.GetString("TenSP"), reader.GetString("TenLoai"), "silver",
                reader.GetDecimal("GiaBan"), reader.GetDecimal("GiaNiemYet"), reader.GetInt32("Stock"), description)
            {
                Code = code,
                CategoryCode = categoryCode
            });
        }
        return products;
    }

    public ArrayList NapMangSanPham() => new(DocSanPham().ToList());

    public IReadOnlyList<DonHangDTO> DocDonHang(string phone)
    {
        List<DonHangDTO> orders = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT d.MaDH,c.MaKH,c.HoTen,c.SDT,d.DiaChiGiaoHang,d.NgayLap,d.TrangThai,d.TongTien " +
            "FROM DON_HANG d JOIN KHACH_HANG c ON c.MaKH=d.MaKH WHERE c.SDT=@Phone ORDER BY d.NgayLap DESC,d.MaDH";
        using (MySqlCommand command = new(query, connection))
        {
            command.Parameters.AddWithValue("@Phone", phone);
            using MySqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
                orders.Add(new DonHangDTO(reader.GetString("MaDH").Trim(), reader.GetString("HoTen"), reader.GetString("SDT"),
                    reader.GetString("DiaChiGiaoHang"), reader.GetDateTime("NgayLap"), [], reader.GetDecimal("TongTien"))
                {
                    Status = reader.GetString("TrangThai"),
                    CustomerCode = reader.GetString("MaKH").Trim()
                });
        }
        for (int i = 0; i < orders.Count; i++)
        {
            DonHangDTO order = orders[i];
            List<ChiTietDonHangDTO> lines = [];
            using MySqlCommand command = new("SELECT ct.MaSP,p.TenSP,p.MaLoai,p.MoTa,p.GiaNiemYet,ct.DonGiaThucTe,ct.SoLuongDat,CAST(COALESCE(stock.Total,0) AS SIGNED) AS Stock " +
                "FROM CHI_TIET_DON_HANG ct JOIN SAN_PHAM p ON p.MaSP=ct.MaSP LEFT JOIN (SELECT MaSP,SUM(SoLuongTon) AS Total FROM TON_KHO GROUP BY MaSP) stock ON stock.MaSP=p.MaSP " +
                "WHERE ct.MaDH=@Code ORDER BY ct.MaSP", connection);
            command.Parameters.AddWithValue("@Code", order.Code);
            using MySqlDataReader reader = command.ExecuteReader();
            int id = 1;
            while (reader.Read())
            {
                string productCode = reader.GetString("MaSP").Trim();
                string categoryCode = reader.GetString("MaLoai").Trim();
                string spec = reader.IsDBNull(reader.GetOrdinal("MoTa")) ? string.Empty : reader.GetString("MoTa");
                SanPhamDTO product = new(id++, reader.GetString("TenSP"), "Sản phẩm", "silver", reader.GetDecimal("DonGiaThucTe"),
                    reader.GetDecimal("GiaNiemYet"), reader.GetInt32("Stock"), spec) { Code = productCode, CategoryCode = categoryCode };
                lines.Add(new ChiTietDonHangDTO(product, reader.GetInt32("SoLuongDat")));
            }
            orders[i] = order with { Items = lines.AsReadOnly() };
        }
        return orders.AsReadOnly();
    }

    public void HuyDonHang(string code, string phone)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        try
        {
            string status;
            using (MySqlCommand select = new("SELECT d.TrangThai FROM DON_HANG d JOIN KHACH_HANG k ON k.MaKH=d.MaKH WHERE d.MaDH=@Code AND k.SDT=@Phone FOR UPDATE", connection, transaction))
            {
                select.Parameters.AddWithValue("@Code", code);
                select.Parameters.AddWithValue("@Phone", phone);
                object? value = select.ExecuteScalar();
                if (value is null || value == DBNull.Value) throw new InvalidOperationException("Không tìm thấy đơn hàng của số điện thoại này.");
                status = Convert.ToString(value)!.Trim();
            }
            if (status is not ("Chờ duyệt" or "Đang xử lý" or "Chờ xác nhận"))
                throw new InvalidOperationException("Chỉ có thể hủy đơn trước khi Admin xuất giao.");
            using MySqlCommand update = new("UPDATE DON_HANG SET TrangThai='Đã hủy' WHERE MaDH=@Code", connection, transaction);
            update.Parameters.AddWithValue("@Code", code);
            update.ExecuteNonQuery();
            transaction.Commit();
            catalog = null;
        }
        catch { transaction.Rollback(); throw; }
    }
    public void CapNhatSanPham(SanPhamDTO value) => throw new InvalidOperationException("Thông tin sản phẩm chỉ được cập nhật trong trang quản trị.");

    public void CapNhatTrangThaiDonHang(string code, string status) => throw new InvalidOperationException("Trạng thái đơn hàng chỉ được cập nhật trong trang quản trị.");

    public DonHangDTO LuuDonHang(DonHangDTO order)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();
        try
        {
            string customerCode = FindOrCreateCustomer(connection, transaction, order);
            foreach (ChiTietDonHangDTO line in order.Items.OrderBy(x => x.Product.Code, StringComparer.Ordinal))
            {
                using (MySqlCommand product = new("SELECT GiaBan FROM SAN_PHAM WHERE MaSP=@Product AND TrangThai=1 FOR UPDATE", connection, transaction))
                {
                    product.Parameters.AddWithValue("@Product", line.Product.Code);
                    if (product.ExecuteScalar() is not decimal price || price != line.Product.Price)
                        throw new InvalidOperationException("Sản phẩm đã đổi giá hoặc ngừng bán. Vui lòng mở lại cửa hàng và kiểm tra giỏ hàng.");
                }
                using MySqlCommand stock = new("SELECT GREATEST(COALESCE((SELECT SUM(SoLuongTon) FROM TON_KHO WHERE MaSP=@Product),0)-COALESCE((SELECT SUM(ct.SoLuongDat) FROM CHI_TIET_DON_HANG ct JOIN DON_HANG d ON d.MaDH=ct.MaDH WHERE ct.MaSP=@Product AND d.TrangThai IN ('Chờ duyệt','Đang xử lý','Chờ xác nhận','Đã xác nhận','Đã duyệt')),0),0)", connection, transaction);
                stock.Parameters.AddWithValue("@Product", line.Product.Code);
                int available = Convert.ToInt32(stock.ExecuteScalar());
                if (line.Quantity <= 0 || available < line.Quantity)
                    throw new InvalidOperationException($"Không đủ số lượng còn bán cho sản phẩm {line.Product.Name}.");
            }
            string orderCode = CreateOrderCode(connection, transaction);
            using (MySqlCommand header = new("INSERT INTO DON_HANG (MaDH,MaKH,NgayLap,TrangThai,DiaChiGiaoHang,TongTien) VALUES (@Code,@Customer,@Created,@Status,@Address,@Total)", connection, transaction))
            {
                header.Parameters.AddWithValue("@Code", orderCode);
                header.Parameters.AddWithValue("@Customer", customerCode);
                header.Parameters.AddWithValue("@Created", order.Created);
                header.Parameters.AddWithValue("@Status", "Chờ duyệt");
                header.Parameters.AddWithValue("@Address", order.Address);
                header.Parameters.AddWithValue("@Total", order.Total);
                header.ExecuteNonQuery();
            }
            foreach (ChiTietDonHangDTO line in order.Items)
            {
                using MySqlCommand detail = new("INSERT INTO CHI_TIET_DON_HANG (MaDH,MaSP,SoLuongDat,DonGia,TyLeGiamGia,DonGiaThucTe,ThanhTien) VALUES (@Order,@Product,@Quantity,@Price,0,@Price,@LineTotal)", connection, transaction);
                detail.Parameters.AddWithValue("@Order", orderCode);
                detail.Parameters.AddWithValue("@Product", line.Product.Code);
                detail.Parameters.AddWithValue("@Quantity", line.Quantity);
                detail.Parameters.AddWithValue("@Price", line.Product.Price);
                detail.Parameters.AddWithValue("@LineTotal", line.Product.Price * line.Quantity);
                detail.ExecuteNonQuery();
            }
            transaction.Commit();
            catalog = null;
            return order with { Code = orderCode, Status = "Chờ duyệt", CustomerCode = customerCode };
        }
        catch (MySqlException ex)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Không thể lưu đơn hàng. Vui lòng thử lại.", ex);
        }
        catch { transaction.Rollback(); throw; }
    }

    private static string FindOrCreateCustomer(MySqlConnection connection, MySqlTransaction transaction, DonHangDTO order)
    {
        using (MySqlCommand find = new("SELECT MaKH FROM KHACH_HANG WHERE SDT=@Phone ORDER BY MaKH LIMIT 1 FOR UPDATE", connection, transaction))
        {
            find.Parameters.AddWithValue("@Phone", order.Phone);
            object? existing = find.ExecuteScalar();
            if (existing is not null && existing != DBNull.Value) return Convert.ToString(existing)!.Trim();
        }

        for (int attempt = 0; attempt < 10; attempt++)
        {
            string code = $"KH{Guid.NewGuid():N}"[..8].ToUpperInvariant();
            using MySqlCommand insert = new("INSERT IGNORE INTO KHACH_HANG (MaKH,HoTen,SDT,DiaChi,Email) VALUES (@Code,@Name,@Phone,@Address,NULL)", connection, transaction);
            insert.Parameters.AddWithValue("@Code", code);
            insert.Parameters.AddWithValue("@Name", order.Customer);
            insert.Parameters.AddWithValue("@Phone", order.Phone);
            insert.Parameters.AddWithValue("@Address", order.Address);
            if (insert.ExecuteNonQuery() == 1) return code;
        }
        throw new InvalidOperationException("Không thể tạo thông tin khách hàng. Vui lòng thử lại.");
    }

    private static string CreateOrderCode(MySqlConnection connection, MySqlTransaction transaction)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            string code = $"DH{Guid.NewGuid():N}"[..8].ToUpperInvariant();
            using MySqlCommand check = new("SELECT COUNT(*) FROM DON_HANG WHERE MaDH=@Code", connection, transaction);
            check.Parameters.AddWithValue("@Code", code);
            if (Convert.ToInt32(check.ExecuteScalar()) == 0) return code;
        }
        throw new InvalidOperationException("Không thể tạo mã đơn hàng. Vui lòng thử lại.");
    }
}
