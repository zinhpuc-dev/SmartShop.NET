using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class DonHangBUS(IDonHangDAO repository)
{
    private static readonly HashSet<string> AllowedStatuses = ["Chờ duyệt", "Đang xử lý", "Đã duyệt", "Đã xác nhận", "Đang giao", "Đang giao hàng", "Giao thất bại", "Đã nhận hàng hoàn về", "Đã giao", "Đã hủy", "Hoàn thành"];

    public IReadOnlyList<DonHangQuanTriDTO> DocDonHang() => repository.DocDonHang();
    public IReadOnlyList<KhoDTO> DocKho() => repository.DocKho();

    public void CapNhatTrangThai(string orderCode, string status, string warehouseCode)
    {
        string code = ChuanHoa(orderCode, 8, "Mã đơn hàng");
        string normalizedStatus = (status ?? string.Empty).Trim();
        if (!AllowedStatuses.Contains(normalizedStatus)) throw new ArgumentException("Trạng thái đơn hàng không hợp lệ.");
        string warehouse = (warehouseCode ?? string.Empty).Trim().ToUpperInvariant();
        if (warehouse.Length > 6) throw new ArgumentException("Mã kho không hợp lệ.");
        if ((normalizedStatus is "Đang giao" or "Đang giao hàng" or "Đã nhận hàng hoàn về") && warehouse.Length == 0)
            throw new ArgumentException("Cần chọn kho để xuất giao hoặc nhận hàng hoàn.");
        repository.CapNhatTrangThai(code, normalizedStatus, warehouse);
    }

    public ThongKeBanHangDTO ThongKeBanHang(BoLocThoiGianThongKe boLoc)
    {
        var khoang = XuLyKyThongKe.ChuyenThanhKhoang(boLoc);
        return ThongKeBanHang(khoang.TuNgay, khoang.DenTruocNgay);
    }

    public ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to)
    {
        if (from >= to) throw new ArgumentException("Khoảng thời gian báo cáo không hợp lệ.");
        return repository.ThongKeBanHang(from, to);
    }

    private static string ChuanHoa(string value, int maxLength, string label)
    {
        string code = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length is 0 || code.Length > maxLength) throw new ArgumentException($"{label} phải từ 1 đến {maxLength} ký tự.");
        return code;
    }
}
