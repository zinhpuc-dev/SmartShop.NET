using SmartShop.DTO;

namespace SmartShop.DTO.Contracts;

public interface ISanVoucherDAO
{
    LuotSanVoucherDTO BatDau(string soDienThoai, DateTime ngayGio);
    LuotSanVoucherDTO MoO(long maLuot, string soDienThoai, int viTriO, DateTime ngayGio);
}
