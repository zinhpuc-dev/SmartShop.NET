namespace SmartShop.DTO.Contracts;

public interface IKhuyenMaiDAO
{
    List<KhuyenMaiDTO> DocKhuyenMai();
    void ThemKhuyenMai(DuLieuKhuyenMai draft);
    void SuaKhuyenMai(DuLieuKhuyenMai draft);
    List<MaGiamGiaDTO> DocMaGiamGia();
    MaGiamGiaDTO? DocMaGiamGiaTheoMa(string code);
    void ThemMaGiamGia(DuLieuMaGiamGia draft);
    void SuaMaGiamGia(DuLieuMaGiamGia draft);
}
