using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class KhachHangBUS : DanhMucBUS<KhachHangDTO, DuLieuKhachHang>
{
    private readonly IKhachHangDAO duLieu;

    public KhachHangBUS(IKhachHangDAO repository)
        : base(repository, "khách hàng", "KH", 6) { duLieu = repository; }

    public LichSuMuaHangDTO DocLichSuMuaHang(string code)
    {
        var customer = LayTheoMa(code);
        var orders = duLieu.DocDonHang(customer.Code);
        // Đơn hủy, thất bại hoặc đang xử lý không được cộng vào giá trị đã mua.
        var completed = orders.Where(order => order.TrangThai is "Đã giao" or "Hoàn thành").ToList();
        return new(orders, completed.Count, completed.Sum(order => order.TongTien));
    }

    public List<ChiTietDonHangAdminDTO> DocChiTietDonHang(string customerCode, string orderCode)
    {
        var customer = LayTheoMa(customerCode);
        string code = ChuanHoaChuoi(orderCode).ToUpperInvariant();
        if (code.Length is 0 or > 8) throw new InvalidOperationException("Mã đơn hàng không hợp lệ.");
        return duLieu.DocChiTietDonHang(customer.Code, code);
    }

    public KhachHangDTO Them(DuLieuKhachHang draft)
    {
        var dto = TaoDuLieu(draft);
        KiemTraTrung(dto);
        var saved = KhoDuLieu.Them(dto);
        DanhSachDaNap.Add(saved);
        return saved;
    }

    public KhachHangDTO Sua(string code, DuLieuKhachHang draft)
    {
        var existing = LayTheoMa(code);
        int index = DanhSachDaNap.IndexOf(existing);
        var dto = TaoDuLieu(draft);
        if (dto.Code != existing.Code) throw new InvalidOperationException("Mã khách hàng không được sửa.");
        KiemTraTrung(dto, existing.Code);
        var saved = KhoDuLieu.Sua(dto);
        DanhSachDaNap[index] = saved;
        return saved;
    }

    public void Xoa(string code)
    {
        var existing = LayTheoMa(code);
        KhoDuLieu.Xoa(existing.Code);
        DanhSachDaNap.Remove(existing);
    }

    protected override DuLieuKhachHang ChuanHoa(DuLieuKhachHang value) => new()
    {
        Code = ChuanHoaChuoi(value.Code).ToUpperInvariant(),
        Name = ChuanHoaChuoi(value.Name),
        Phone = ChuanHoaChuoi(value.Phone),
        Email = ChuanHoaChuoi(value.Email),
        Address = ChuanHoaChuoi(value.Address)
    };

    protected override KhachHangDTO TaoDTO(DuLieuKhachHang value) => new(value.Code, value.Name, value.Phone, value.Email, value.Address);

    protected override string LayTruongRieng(KhachHangDTO value) => value.Address;

    protected override Func<KhachHangDTO, bool> TaoBoLoc(BoLocDanhMuc? filter) =>
        TimKiemDanhMucNangCao.LocKhachHang(filter);
}
