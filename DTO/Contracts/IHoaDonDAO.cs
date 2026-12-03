namespace SmartShop.DTO.Contracts;

public interface IHoaDonDAO
{
    List<HoaDonDTO> DocHoaDon();
    void LapHoaDon(string orderCode, string employeeCode, string paymentMethod);
    void SuaHoaDon(string invoiceCode, string employeeCode, string paymentMethod);
    void XoaHoaDon(string invoiceCode);
    void DanhDauDaThanhToan(string invoiceCode);
}
