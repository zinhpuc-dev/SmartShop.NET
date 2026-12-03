using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class DonHangBUS(IDonHangDAO repository)
{
    private static readonly HashSet<string> AllowedStatuses = ["Chờ duyệt", "Đang xử lý", "Đã duyệt", "Đã xác nhận", "Đang giao", "Đang giao hàng", "Giao thất bại", "Đã nhận hàng hoàn về", "Đã giao", "Đã hủy", "Hoàn thành"];

    public List<DonHangAdminDTO> DocDonHang() => repository.DocDonHang();

    public void CapNhatTrangThai(string orderCode, string status)
    {
        string code = (orderCode ?? string.Empty).Trim().ToUpperInvariant();
        string nextStatus = (status ?? string.Empty).Trim();
        if (code.Length == 0) throw new ArgumentException("Mã đơn hàng không được để trống.");
        if (!AllowedStatuses.Contains(nextStatus)) throw new ArgumentException("Trạng thái đơn hàng không hợp lệ.");
        repository.CapNhatTrangThai(code, nextStatus);
    }
}
