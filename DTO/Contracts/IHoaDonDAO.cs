namespace SmartShop.DTO.Contracts;

public interface IHoaDonDAO
{
    List<HoaDonDTO> DocHoaDon();
    void LapHoaDon(string orderCode, string employeeCode, string paymentMethod);
    void DanhDauDaThanhToan(string invoiceCode);
}
