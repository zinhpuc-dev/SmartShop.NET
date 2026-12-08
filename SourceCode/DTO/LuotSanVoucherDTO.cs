namespace SmartShop.DTO;

public sealed record LuotSanVoucherDTO(
    long Id,
    int SoLanMo,
    int ODaMo,
    string TrangThai,
    string? MaVoucher,
    int? ViTriThang = null);
