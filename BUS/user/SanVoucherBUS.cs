using System.Text.RegularExpressions;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class SanVoucherBUS(ISanVoucherDAO repository)
{
    private static readonly Regex SoDienThoaiHopLe = new(@"^0[0-9]{9}$", RegexOptions.Compiled);

    public LuotSanVoucherDTO BatDau(string soDienThoai)
    {
        string phone = ChuanHoaSoDienThoai(soDienThoai);
        return repository.BatDau(phone, DateTime.Now);
    }

    public LuotSanVoucherDTO MoO(long maLuot, string soDienThoai, int viTriO)
    {
        string phone = ChuanHoaSoDienThoai(soDienThoai);
        if (maLuot <= 0) throw new ArgumentOutOfRangeException(nameof(maLuot));
        if (viTriO is < 0 or > 8) throw new ArgumentOutOfRangeException(nameof(viTriO));
        return repository.MoO(maLuot, phone, viTriO, DateTime.Now);
    }

    private static string ChuanHoaSoDienThoai(string soDienThoai)
    {
        string phone = soDienThoai?.Trim() ?? string.Empty;
        if (!SoDienThoaiHopLe.IsMatch(phone))
            throw new ArgumentException("Nhập số điện thoại gồm 10 chữ số và bắt đầu bằng số 0.", nameof(soDienThoai));
        return phone;
    }
}
