namespace SmartShop.DTO.Contracts;

public interface IDonHangDAO
{
    List<DonHangAdminDTO> DocDonHang();
    void CapNhatTrangThai(string orderCode, string status, string warehouseCode);
    List<KhoDTO> DocKho();
}
