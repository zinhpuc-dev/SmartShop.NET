using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class DonHangBUS(IDonHangDAO repository)
{
    private static readonly HashSet<string> AllowedStatuses = ["Chờ duyệt", "Đang xử lý", "Đã duyệt", "Đã xác nhận", "Đang giao", "Đang giao hàng", "Giao thất bại", "Đã nhận hàng hoàn về", "Đã giao", "Đã hủy", "Hoàn thành"];

    public List<DonHangAdminDTO> DocDonHang() => repository.DocDonHang();
    public List<KhoDTO> DocKho() => repository.DocKho();

    public void CapNhatTrangThai(string orderCode, string status, string warehouseCode)
    {
        string code = ChuanHoa(orderCode, "Mã đơn hàng");
        string normalizedStatus = (status ?? string.Empty).Trim();
        if (!AllowedStatuses.Contains(normalizedStatus)) throw new ArgumentException("Trạng thái đơn hàng không hợp lệ.");
        string warehouse = (warehouseCode ?? string.Empty).Trim().ToUpperInvariant();
        if ((normalizedStatus is "Đang giao" or "Đang giao hàng" or "Đã nhận hàng hoàn về") && warehouse.Length == 0)
            throw new ArgumentException("Cần chọn kho để xuất giao hoặc nhận hàng hoàn.");
        repository.CapNhatTrangThai(code, normalizedStatus, warehouse);
    }

    private static string ChuanHoa(string value, string label)
    {
        string code = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length == 0) throw new ArgumentException($"{label} không được để trống.");
        return code;
    }
}
