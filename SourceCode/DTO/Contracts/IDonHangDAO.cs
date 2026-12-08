namespace SmartShop.DTO.Contracts;

public interface IDonHangDAO
{
    IReadOnlyList<DonHangQuanTriDTO> DocDonHang();
    void CapNhatTrangThai(string orderCode, string status);
    IReadOnlyList<KhoDTO> DocKho();
}
