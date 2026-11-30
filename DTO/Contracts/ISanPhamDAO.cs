using SmartShop.DTO;

namespace SmartShop.DTO.Contracts;

public interface ISanPhamDAO
{
    List<SanPhamAdminDTO> DocDanhSach();
    List<SanPhamAdminDTO> TimKiem(string keyword);
    SanPhamAdminDTO? DocTheoMa(string maSP);
    List<LoaiSanPhamDTO> DocLoaiSanPham();
    void ThemLoaiSanPham(LoaiSanPhamDTO category);
    void SuaLoaiSanPham(LoaiSanPhamDTO category);
    void XoaLoaiSanPham(string maLoai);
    List<TonKhoSanPhamDTO> DocTonKhoTheoSanPham(string maSP);
    void Them(SanPhamAdminDTO product);
    void Sua(SanPhamAdminDTO product);
    void Xoa(string maSP);
    void DoiTrangThai(string maSP, bool active);
}
