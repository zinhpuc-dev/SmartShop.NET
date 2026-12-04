namespace SmartShop.Business.Models;

/// <summary>
/// Quy tắc miền của Đơn hàng trong Class Diagram. Repository SQL vẫn là nơi
/// thực hiện giao dịch và khóa dòng; lớp này giữ các quy tắc chuyển trạng thái
/// để chúng có thể được kiểm thử độc lập với SQL Server.
/// </summary>
public sealed class Order
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Transitions =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["Chờ duyệt"] = new HashSet<string>(["Đã duyệt", "Đã hủy"], StringComparer.Ordinal),
            ["Đã duyệt"] = new HashSet<string>(["Đang giao", "Đã hủy"], StringComparer.Ordinal),
            ["Đang giao"] = new HashSet<string>(["Hoàn thành", "Giao thất bại"], StringComparer.Ordinal),
            ["Giao thất bại"] = new HashSet<string>(),
            ["Hoàn thành"] = new HashSet<string>(),
            ["Đã hủy"] = new HashSet<string>()
        };

    public Order(string code, string paymentMethod, string status = "Chờ duyệt", string paymentStatus = "Chưa thu")
    {
        MaDH = code;
        PhuongThucThanhToan = paymentMethod;
        TrangThai = status;
        TrangThaiThanhToan = paymentStatus;
    }

    public string MaDH { get; }
    public string TrangThai { get; private set; }
    public string PhuongThucThanhToan { get; }
    public string TrangThaiThanhToan { get; private set; }
    public string? MaGiaoDichNganHang { get; private set; }
    public DateTime? NgayXacNhanThu { get; private set; }
    public DateTime? NgayYeuCauHuy { get; private set; }
    public decimal SoTienGiam { get; private set; }

    public void ApDungVoucher(decimal discount) => SoTienGiam = Math.Max(0, discount);
    public bool CoTheHuy() => TrangThai == "Chờ duyệt" && TrangThaiThanhToan == "Chưa thu" && NgayYeuCauHuy is null;

    public void YeuCauHuy()
    {
        if (TrangThai != "Chờ duyệt") throw new InvalidOperationException("Đơn hàng không còn chờ duyệt.");
        NgayYeuCauHuy = DateTime.UtcNow;
    }

    public void ChuyenTrangThai(string trangThaiMoi)
    {
        if (!Transitions.TryGetValue(TrangThai, out var allowed) || !allowed.Contains(trangThaiMoi))
            throw new InvalidOperationException($"Không thể chuyển đơn từ {TrangThai} sang {trangThaiMoi}.");
        TrangThai = trangThaiMoi;
    }

    public void XacNhanThu(string? maGiaoDich, string nhanVien)
    {
        if (string.IsNullOrWhiteSpace(nhanVien)) throw new ArgumentException("Thiếu nhân viên xác nhận.", nameof(nhanVien));
        if (PhuongThucThanhToan == "Chuyển khoản" && string.IsNullOrWhiteSpace(maGiaoDich))
            throw new ArgumentException("Chuyển khoản cần mã giao dịch.", nameof(maGiaoDich));
        TrangThaiThanhToan = "Đã thu";
        MaGiaoDichNganHang = maGiaoDich?.Trim();
        NgayXacNhanThu = DateTime.UtcNow;
    }
}

public sealed class Voucher(
    string code,
    decimal percentDiscount,
    decimal fixedDiscount,
    decimal minimumOrderValue,
    int usageLimit,
    int usedCount,
    DateTime startAt,
    DateTime endAt,
    bool active = true)
{
    public string MaCode { get; } = code;
    public int SoLuongDaSuDung { get; private set; } = usedCount;

    public bool KiemTraDieuKien(decimal orderTotal, DateTime at) =>
        active && at >= startAt && at <= endAt && orderTotal >= minimumOrderValue && SoLuongDaSuDung < usageLimit;

    public decimal TinhSoTienGiam(decimal orderTotal) =>
        Math.Min(Math.Max(0, orderTotal), Math.Max(0, fixedDiscount + orderTotal * percentDiscount / 100m));

    public void GhiNhanSuDung()
    {
        if (SoLuongDaSuDung >= usageLimit) throw new InvalidOperationException("Voucher đã hết lượt sử dụng.");
        SoLuongDaSuDung++;
    }

    public void HoanLuot()
    {
        if (SoLuongDaSuDung > 0) SoLuongDaSuDung--;
    }
}
