using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class HoaDonBUS(IHoaDonDAO repository)
{
    public List<HoaDonDTO> DocHoaDon() => repository.DocHoaDon();

    public void LapHoaDon(string orderCode, string employeeCode, string paymentMethod)
    {
        string order = (orderCode ?? "").Trim().ToUpperInvariant();
        string employee = (employeeCode ?? "").Trim().ToUpperInvariant();
        if (order.Length == 0 || employee.Length == 0)
            throw new ArgumentException("Vui lòng chọn đơn hàng và nhân viên lập hóa đơn.");
        if (paymentMethod is not ("Tiền mặt" or "Chuyển khoản" or "COD"))
            throw new ArgumentException("Phương thức thanh toán không hợp lệ.");
        repository.LapHoaDon(order, employee, paymentMethod);
    }

    public void SuaHoaDon(string invoiceCode, string employeeCode, string paymentMethod)
    {
        string code = (invoiceCode ?? "").Trim().ToUpperInvariant();
        string employee = (employeeCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0 || employee.Length == 0) throw new ArgumentException("Vui lòng chọn hóa đơn và nhân viên.");
        if (paymentMethod is not ("Tiền mặt" or "Chuyển khoản" or "COD")) throw new ArgumentException("Phương thức thanh toán không hợp lệ.");
        repository.SuaHoaDon(code, employee, paymentMethod);
    }

    public void XoaHoaDon(string invoiceCode)
    {
        string code = (invoiceCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) throw new ArgumentException("Mã hóa đơn không được để trống.");
        repository.XoaHoaDon(code);
    }
    public void DanhDauDaThanhToan(string invoiceCode)
    {
        string code = (invoiceCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) throw new ArgumentException("Mã hóa đơn không được để trống.");
        repository.DanhDauDaThanhToan(code);
    }
}
