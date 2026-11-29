namespace SmartShop.Database.Entities;

// Entity names and keys mirror the 19 relations in the current report's Class Diagram/RDM.
public sealed record LoaiSanPham(string MaLoai, bool TrangThai);
public sealed record Kho(string MaKho, string TenKho);
public sealed record KhachHang(string MaKH, string HoTen, string SDT, string DiaChi, string? Email);
public sealed record NhanVien(string MaNV, string TenNV, string ChucVu, string? SDT, string? Email);
public sealed record NhaCungCap(string MaNCC, string TenNCC, string DiaChi, string? Email, string? SDT);
public sealed record SanPham(string MaSP, string MaLoai, string TenSP, string? MoTa, string DonViTinh, decimal GiaNiemYet, decimal GiaBan, bool TrangThai);
public sealed record GioHang(string MaGioHang, string MaKH, DateTime NgayTao, DateTime? NgayCapNhat);
public sealed record ChiTietGioHang(string MaGioHang, string MaSP, int SoLuong);
public sealed record TonKho(string MaKho, string MaSP, int SoLuongTon);
public sealed record DonHang(string MaDH, string MaKH, DateTime NgayLap, string TrangThai, string DiaChiGiaoHang, decimal TongTien, string PhuongThucThanhToan, string TrangThaiThanhToan, string? MaGiaoDichNganHang, DateTime? NgayXacNhanThu, string? MaNVXacNhanThu, DateTime? NgayYeuCauHuy);
public sealed record ChiTietDonHang(string MaDH, string MaSP, int SoLuongDat, decimal DonGia, decimal TyLeGiamGia, decimal DonGiaThucTe, decimal ThanhTien);
public sealed record PhieuNhap(string MaPN, string MaNCC, string MaKho, DateTime NgayNhap);
public sealed record ChiTietPhieuNhap(string MaPN, string MaSP, int SoLuongNhap, decimal DonGiaNhap, decimal ThanhTien);
public sealed record KhuyenMaiKhachHang(string MaKM, string MaKH, int SoLanSuDung, int SoLanDaSuDung, bool TrangThai);
public sealed record Voucher(string MaVoucher, string MaKM, string MaCode, decimal PhanTramGiam, decimal SoTienGiam, decimal GiaTriDonToiThieu, int SoLuong, int SoLuongDaSuDung, DateTime NgayBatDau, DateTime NgayKetThuc, bool TrangThai);
public sealed record KhuyenMai(string MaKM, string TenKM, string? MoTa, string LoaiKhuyenMai, string HinhThucGiam, decimal GiaTriGiam, decimal GiaTriDonToiThieu, DateTime NgayBatDau, DateTime NgayKetThuc, bool TrangThai);
public sealed record ChiTietKhuyenMai(string MaKM, string MaSP, decimal PhanTramGiam, decimal SoTienGiam);
public sealed record HoaDon(string MaHoaDon, string MaDH, string MaNV, DateTime NgayLapHoaDon, decimal TongTienHoaDon, string TrangThai);
public sealed record HoaDonKhuyenMai(string MaHoaDon, string MaKM, string? MaVoucher, decimal SoTienGiam);
