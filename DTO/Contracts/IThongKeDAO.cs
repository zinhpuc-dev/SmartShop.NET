namespace SmartShop.DTO.Contracts;

public interface IThongKeDAO
{
    ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to);
    IReadOnlyList<DoanhThuThangDTO> DoanhThuTheoThang(DateTime from, DateTime to);
    ThongKePhanTichDTO ThongKePhanTich(DateTime from, DateTime to);
}
