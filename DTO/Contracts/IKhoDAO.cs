namespace SmartShop.DTO.Contracts;

public interface IKhoDAO
{
    List<KhoDTO> DocDanhSach();
    KhoDTO? DocTheoMa(string code);
    void Them(KhoDTO warehouse);
    void Sua(KhoDTO warehouse);
    void Xoa(string code);
    List<PhieuNhapDTO> DocPhieuNhap();
    void LapPhieuNhap(DuLieuPhieuNhap draft);
    List<ChiTietPhieuNhapDTO> DocChiTietPhieuNhap(string code);
    List<TonKhoDTO> DocTonKho();
}
