namespace SmartShop.DTO.Contracts;

public interface IKhachHangDAO : IDanhMucDAO<KhachHangDTO>
{
    List<DonHangKhachHangDTO> DocDonHang(string maKhachHang);
    List<ChiTietDonHangAdminDTO> DocChiTietDonHang(string maKhachHang, string maDonHang);
}
