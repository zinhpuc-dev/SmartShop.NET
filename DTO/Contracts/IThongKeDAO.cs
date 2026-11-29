namespace SmartShop.DTO.Contracts;

public interface IThongKeDAO
{
    ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to);
}
