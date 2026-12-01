namespace SmartShop.DTO.Contracts;

public interface IThongKeDAO
{
    ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to);
    List<DoanhThuThangDTO> DoanhThuTheoThang(DateTime from, DateTime to);
    ThongKePhanTichDTO ThongKePhanTich(DateTime from, DateTime to);
    ThongKeKhachHangDTO ThongKeKhachHang(DateTime from, DateTime to);
    List<XepHangNhanVienDTO> XepHangNhanVien(DateTime from, DateTime to);
}
