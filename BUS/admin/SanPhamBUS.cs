using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS
{
    public class SanPhamBUS
    {
        private readonly ISanPhamDAO dao;
        private List<SanPhamAdminDTO>? products;

        public SanPhamBUS(ISanPhamDAO dao)
        {
            this.dao = dao ?? throw new ArgumentNullException(nameof(dao));
        }

        public List<SanPhamAdminDTO> DocDanhSach()
        {
            products = dao.DocDanhSach().ToList();
            return products;
        }

        public List<SanPhamAdminDTO> TimKiem(string keyword)
        {
            return TimKiem(keyword, null);
        }

        public List<SanPhamAdminDTO> TimKiem(string? keyword, string? category, BoLocDanhMuc? filter = null)
        {
            var matches = TimKiemDanhMucNangCao.LocSanPham(filter);
            if (products is null) DocDanhSach();
            var term = XuLyChuoiTimKiem.ChuanHoa((keyword ?? "").Trim());
            return products!
                .Where(matches)
                .Where(value => (string.IsNullOrEmpty(category) || value.MaLoai == category)
                    && (term.Length == 0
                        || XuLyChuoiTimKiem.ChuanHoa(value.MaSP).Contains(term, StringComparison.OrdinalIgnoreCase)
                        || XuLyChuoiTimKiem.ChuanHoa(value.TenSP).Contains(term, StringComparison.OrdinalIgnoreCase)))
                .Select(value => value with { }).ToList();
        }

        public SanPhamAdminDTO? LayTheoMa(string maSP) => dao.DocTheoMa(ChuanHoaMa(maSP, "Mã sản phẩm"));

        public List<LoaiSanPhamDTO> DocLoaiSanPham() => dao.DocLoaiSanPham();

        public List<TonKhoSanPhamDTO> DocTonKho(string maSP) => dao.DocTonKhoTheoSanPham(ChuanHoaMa(maSP, "Mã sản phẩm"));

        public void LuuLoaiSanPham(LoaiSanPhamDTO category, bool editing)
        {
            ArgumentNullException.ThrowIfNull(category);
            category.MaLoai = ChuanHoaMa(category.MaLoai, "Mã loại sản phẩm");
            if (editing) dao.SuaLoaiSanPham(category);
            else dao.ThemLoaiSanPham(category);
        }

        public void XoaLoaiSanPham(string maLoai)
        {
            dao.XoaLoaiSanPham(ChuanHoaMa(maLoai, "Mã loại sản phẩm"));
        }

        public void Sua(SanPhamAdminDTO pm)
        {
            KiemTraDuLieu(pm);
            dao.Sua(pm);
            DocDanhSach();
        }

        public void Them(SanPhamAdminDTO pm)
        {
            KiemTraDuLieu(pm);
            dao.Them(pm);
            DocDanhSach();
        }

        public void Xoa(string maSP)
        {
            string code = ChuanHoaMa(maSP, "Mã sản phẩm");
            dao.Xoa(code);
            DocDanhSach();
        }

        public void DoiTrangThai(string maSP, bool active)
        {
            string code = ChuanHoaMa(maSP, "Mã sản phẩm");
            dao.DoiTrangThai(code, active);
            DocDanhSach();
        }

        private static void KiemTraDuLieu(SanPhamAdminDTO pm)
        {
            ArgumentNullException.ThrowIfNull(pm);
            pm.MaSP = ChuanHoaMa(pm.MaSP, "Mã sản phẩm");
            pm.MaLoai = ChuanHoaMa(pm.MaLoai, "Mã loại sản phẩm");
            pm.TenSP = pm.TenSP.Trim();
            pm.DonViTinh = pm.DonViTinh.Trim();
            pm.MoTa = pm.MoTa?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(pm.MaSP) || string.IsNullOrWhiteSpace(pm.MaLoai) ||
                string.IsNullOrWhiteSpace(pm.TenSP) || string.IsNullOrWhiteSpace(pm.DonViTinh) ||
                string.IsNullOrWhiteSpace(pm.TrangThai))
                throw new ArgumentException("Thông tin sản phẩm bắt buộc không được để trống.");
            if (decimal.Round(pm.GiaNiemYet, 2) != pm.GiaNiemYet || decimal.Round(pm.GiaBan, 2) != pm.GiaBan)
                throw new ArgumentException("Giá sản phẩm chỉ được có tối đa hai chữ số thập phân.");
            if (pm.GiaNiemYet < 0 || pm.GiaBan < 0)
                throw new ArgumentException("Giá sản phẩm không được âm.");
            if (pm.TrangThai is not ("0" or "1"))
                throw new ArgumentException("Trạng thái sản phẩm không hợp lệ.");
            if (pm.GiaNiemYet > 9999999999999999.99m || pm.GiaBan > 9999999999999999.99m)
                throw new ArgumentException("Giá sản phẩm vượt quá giới hạn lưu trữ.");
        }

        private static string ChuanHoaMa(string code, string label)
        {
            string normalized = code?.Trim().ToUpperInvariant() ?? string.Empty;
            if (normalized.Length == 0) throw new ArgumentException($"{label} không được để trống.");
            return normalized;
        }
    }
}
