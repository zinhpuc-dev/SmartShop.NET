# Thực hành BUS và DAO: thống kê, tìm kiếm

Tài liệu mẫu để đọc và thực hành riêng; không được nối vào ứng dụng. Luồng gọi: **GUI → BUS → DAO → MySQL**. DAO chạy SQL có tham số; BUS kiểm tra dữ liệu đầu vào rồi gọi DAO.

## Thống kê

DTO dùng cho ví dụ top sản phẩm:

```csharp
public sealed record SanPhamBanChayDTO(string MaSP, string TenSP, int SoLuong, decimal DoanhThu);
```

### DAO thống kê

```csharp
using MySql.Data.MySqlClient;
using SmartShop.DTO;

namespace SmartShop.DAO;

public sealed class ThongKeDAO(string connectionString)
{
    // Dễ: đếm sản phẩm.
    public int DemSanPham()
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand command = new("SELECT COUNT(*) FROM SAN_PHAM", connection);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    // Vừa: tính doanh thu trong khoảng ngày.
    public decimal DoanhThuTrongKy(DateTime tuNgay, DateTime denTruocNgay)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT COALESCE(SUM(TongTien),0) FROM DON_HANG " +
            "WHERE TrangThai IN ('Đã giao','Hoàn thành') AND NgayLap>=@From AND NgayLap<@To";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", tuNgay);
        command.Parameters.AddWithValue("@To", denTruocNgay);
        return Convert.ToDecimal(command.ExecuteScalar());
    }

    // Nâng cao: doanh thu từng tháng để vẽ biểu đồ.
    public List<DoanhThuThangDTO> DoanhThuTheoThang(DateTime tuNgay, DateTime denTruocNgay)
    {
        List<DoanhThuThangDTO> rows = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT MONTH(NgayLap) AS Month, COALESCE(SUM(TongTien),0) AS Revenue " +
            "FROM DON_HANG WHERE TrangThai IN ('Đã giao','Hoàn thành') " +
            "AND NgayLap>=@From AND NgayLap<@To GROUP BY MONTH(NgayLap) ORDER BY Month";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", tuNgay);
        command.Parameters.AddWithValue("@To", denTruocNgay);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read())
            rows.Add(new DoanhThuThangDTO(reader.GetInt32("Month"), reader.GetDecimal("Revenue")));
        return rows;
    }

    // Nâng cao: xếp hạng sản phẩm theo số lượng đã bán.
    public List<SanPhamBanChayDTO> TopSanPham(DateTime tuNgay, DateTime denTruocNgay, int soLuong)
    {
        List<SanPhamBanChayDTO> rows = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT p.MaSP,p.TenSP,SUM(ct.SoLuongDat) AS SoLuong,SUM(ct.ThanhTien) AS DoanhThu " +
            "FROM CHI_TIET_DON_HANG ct JOIN DON_HANG d ON d.MaDH=ct.MaDH " +
            "JOIN SAN_PHAM p ON p.MaSP=ct.MaSP " +
            "WHERE d.TrangThai IN ('Đã giao','Hoàn thành') AND d.NgayLap>=@From AND d.NgayLap<@To " +
            "GROUP BY p.MaSP,p.TenSP ORDER BY SoLuong DESC LIMIT @Limit";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@From", tuNgay);
        command.Parameters.AddWithValue("@To", denTruocNgay);
        command.Parameters.AddWithValue("@Limit", soLuong);
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read())
            rows.Add(new SanPhamBanChayDTO(reader.GetString("MaSP").Trim(), reader.GetString("TenSP"),
                reader.GetInt32("SoLuong"), reader.GetDecimal("DoanhThu")));
        return rows;
    }
}
```

### BUS thống kê

```csharp
using SmartShop.DTO;
using SmartShop.DAO;

namespace SmartShop.BUS;

public sealed class ThongKeBUS(ThongKeDAO dao)
{
    public int DemSanPham() => dao.DemSanPham();

    public decimal DoanhThuTrongKy(DateTime tuNgay, DateTime denTruocNgay)
    {
        if (tuNgay >= denTruocNgay)
            throw new ArgumentException("Khoảng ngày thống kê không hợp lệ.");
        return dao.DoanhThuTrongKy(tuNgay, denTruocNgay);
    }

    public List<DoanhThuThangDTO> DoanhThuTheoNam(int nam)
    {
        if (nam < 2000 || nam > DateTime.Today.Year + 1)
            throw new ArgumentOutOfRangeException(nameof(nam), "Năm không hợp lệ.");

        DateTime tuNgay = new(nam, 1, 1);
        DateTime denTruocNgay = tuNgay.AddYears(1);
        var daCoDoanhThu = dao.DoanhThuTheoThang(tuNgay, denTruocNgay)
            .ToDictionary(row => row.Month, row => row.Revenue);

        return Enumerable.Range(1, 12)
            .Select(thang => new DoanhThuThangDTO(thang, daCoDoanhThu.GetValueOrDefault(thang)))
            .ToList();
    }

    public List<SanPhamBanChayDTO> TopSanPham(DateTime tuNgay, DateTime denTruocNgay, int soLuong = 5)
    {
        if (tuNgay >= denTruocNgay)
            throw new ArgumentException("Khoảng ngày thống kê không hợp lệ.");
        if (soLuong is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(soLuong), "Số lượng kết quả phải từ 1 đến 100.");
        return dao.TopSanPham(tuNgay, denTruocNgay, soLuong);
    }
}
```

## Tìm kiếm sản phẩm

Ví dụ dùng `SanPhamAdminDTO` hiện có trong repo.

### DAO tìm kiếm

```csharp
using System.Text;
using MySql.Data.MySqlClient;
using SmartShop.DTO;

namespace SmartShop.DAO;

public sealed class TimKiemSanPhamDAO(string connectionString)
{
    // Dễ: tìm đúng mã sản phẩm.
    public SanPhamAdminDTO? TimTheoMa(string maSP)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand command = new(
            "SELECT MaSP,MaLoai,TenSP,MoTa,DonViTinh,GiaNiemYet,GiaBan,TrangThai " +
            "FROM SAN_PHAM WHERE MaSP=@Code", connection);
        command.Parameters.AddWithValue("@Code", maSP);
        using MySqlDataReader reader = command.ExecuteReader();
        return reader.Read() ? DocSanPham(reader) : null;
    }

    // Vừa: tìm trong mã hoặc tên.
    public List<SanPhamAdminDTO> TimTheoTuKhoa(string tuKhoa)
    {
        List<SanPhamAdminDTO> rows = [];
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        const string query = "SELECT MaSP,MaLoai,TenSP,MoTa,DonViTinh,GiaNiemYet,GiaBan,TrangThai " +
            "FROM SAN_PHAM WHERE MaSP LIKE @Text OR TenSP LIKE @Text ORDER BY TenSP";
        using MySqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@Text", $"%{tuKhoa}%");
        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(DocSanPham(reader));
        return rows;
    }

    // Nâng cao: ghép bộ lọc tùy chọn, giá trị vẫn truyền bằng parameter.
    public List<SanPhamAdminDTO> TimNangCao(
        string? tuKhoa, string? maLoai, decimal? giaTu, decimal? giaDen, bool? dangBan)
    {
        List<SanPhamAdminDTO> rows = [];
        StringBuilder query = new(
            "SELECT MaSP,MaLoai,TenSP,MoTa,DonViTinh,GiaNiemYet,GiaBan,TrangThai FROM SAN_PHAM WHERE 1=1");

        if (!string.IsNullOrWhiteSpace(tuKhoa)) query.Append(" AND (MaSP LIKE @Text OR TenSP LIKE @Text)");
        if (!string.IsNullOrWhiteSpace(maLoai)) query.Append(" AND MaLoai=@Category");
        if (giaTu.HasValue) query.Append(" AND GiaBan>=@MinPrice");
        if (giaDen.HasValue) query.Append(" AND GiaBan<=@MaxPrice");
        if (dangBan.HasValue) query.Append(" AND TrangThai=@Active");
        query.Append(" ORDER BY TenSP");

        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlCommand command = new(query.ToString(), connection);
        if (!string.IsNullOrWhiteSpace(tuKhoa)) command.Parameters.AddWithValue("@Text", $"%{tuKhoa.Trim()}%");
        if (!string.IsNullOrWhiteSpace(maLoai)) command.Parameters.AddWithValue("@Category", maLoai.Trim());
        if (giaTu.HasValue) command.Parameters.AddWithValue("@MinPrice", giaTu.Value);
        if (giaDen.HasValue) command.Parameters.AddWithValue("@MaxPrice", giaDen.Value);
        if (dangBan.HasValue) command.Parameters.AddWithValue("@Active", dangBan.Value);

        using MySqlDataReader reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(DocSanPham(reader));
        return rows;
    }

    private static SanPhamAdminDTO DocSanPham(MySqlDataReader reader) => new(
        reader.GetString("MaSP").Trim(), reader.GetString("MaLoai").Trim(), reader.GetString("TenSP"),
        reader.IsDBNull(reader.GetOrdinal("MoTa")) ? "" : reader.GetString("MoTa"), reader.GetString("DonViTinh"),
        reader.GetDecimal("GiaNiemYet"), reader.GetDecimal("GiaBan"), reader.GetBoolean("TrangThai") ? "1" : "0");
}
```

### BUS tìm kiếm

```csharp
using SmartShop.DTO;
using SmartShop.DAO;

namespace SmartShop.BUS;

public sealed class TimKiemSanPhamBUS(TimKiemSanPhamDAO dao)
{
    public SanPhamAdminDTO? TimTheoMa(string maSP)
    {
        string ma = (maSP ?? "").Trim().ToUpperInvariant();
        if (ma.Length is 0 or > 8)
            throw new ArgumentException("Mã sản phẩm phải từ 1 đến 8 ký tự.");
        return dao.TimTheoMa(ma);
    }

    public List<SanPhamAdminDTO> TimTheoTuKhoa(string tuKhoa)
    {
        string text = (tuKhoa ?? "").Trim();
        if (text.Length > 200)
            throw new ArgumentException("Từ khóa tối đa 200 ký tự.");
        return dao.TimTheoTuKhoa(text);
    }

    public List<SanPhamAdminDTO> TimNangCao(
        string? tuKhoa, string? maLoai, decimal? giaTu, decimal? giaDen, bool? dangBan)
    {
        if (giaTu < 0 || giaDen < 0)
            throw new ArgumentException("Giá tìm kiếm không được âm.");
        if (giaTu.HasValue && giaDen.HasValue && giaTu > giaDen)
            throw new ArgumentException("Giá từ không được lớn hơn giá đến.");
        if (maLoai?.Trim().Length > 6)
            throw new ArgumentException("Mã loại tối đa 6 ký tự.");
        return dao.TimNangCao(tuKhoa?.Trim(), maLoai?.Trim().ToUpperInvariant(), giaTu, giaDen, dangBan);
    }
}
```

## Tự thực hành theo thứ tự

1. Theo một hàm DAO dễ: kết nối → command → parameter → kết quả.
2. Viết BUS gọi hàm DAO và kiểm tra dữ liệu đầu vào.
3. Thêm doanh thu theo kỳ và tìm theo từ khóa.
4. Cuối cùng làm biểu đồ theo tháng, top sản phẩm và tìm kiếm nâng cao.

Ví dụ doanh thu dùng đơn `Đã giao` hoặc `Hoàn thành`, lấy ngày `DON_HANG.NgayLap` và tiền `DON_HANG.TongTien`. Các câu SQL đều dùng parameter.
