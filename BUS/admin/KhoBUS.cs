using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class KhoBUS(IKhoDAO dao)
{
    public IReadOnlyList<KhoDTO> DocDanhSach() => dao.DocDanhSach();
    public IReadOnlyList<PhieuNhapDTO> DocPhieuNhap() => dao.DocPhieuNhap();
    public IReadOnlyList<ChiTietPhieuNhapDTO> DocChiTietPhieuNhap(string code) => dao.DocChiTietPhieuNhap(ChuanHoa(code, "Mã phiếu nhập"));
    public IReadOnlyList<TonKhoDTO> DocTonKho() => dao.DocTonKho();

    public void Luu(KhoDTO warehouse, bool editing)
    {
        ArgumentNullException.ThrowIfNull(warehouse);
        warehouse.Code = ChuanHoa(warehouse.Code, "Mã kho");
        warehouse.Name = warehouse.Name.Trim();
        if (warehouse.Name.Length == 0) throw new ArgumentException("Tên kho không được để trống.");
        if (editing) dao.Sua(warehouse); else dao.Them(warehouse);
    }

    public string GoiYMa()
    {
        HashSet<string> existing = DocDanhSach().Select(item => item.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i <= 99999; i++)
        {
            string code = $"K{i:00000}";
            if (!existing.Contains(code)) return code;
        }
        throw new InvalidOperationException("Không còn mã kho khả dụng.");
    }

    public void Xoa(string code) => dao.Xoa(ChuanHoa(code, "Mã kho"));

    public void LapPhieuNhap(DuLieuPhieuNhap draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        draft.Code = ChuanHoa(draft.Code, "Mã phiếu nhập");
        draft.SupplierCode = ChuanHoa(draft.SupplierCode, "Mã nhà cung cấp");
        draft.WarehouseCode = ChuanHoa(draft.WarehouseCode, "Mã kho");
        if (draft.Lines.Count == 0) throw new ArgumentException("Phiếu nhập cần ít nhất một sản phẩm.");
        if (draft.Lines.Select(x => x.ProductCode.Trim().ToUpperInvariant()).Distinct(StringComparer.Ordinal).Count() != draft.Lines.Count)
            throw new ArgumentException("Mỗi sản phẩm chỉ được xuất hiện một lần trong phiếu nhập.");
        foreach (DuLieuDongNhap line in draft.Lines)
        {
            line.ProductCode = ChuanHoa(line.ProductCode, "Mã sản phẩm");
            if (line.Quantity <= 0) throw new ArgumentException("Số lượng nhập phải lớn hơn 0.");
            if (line.UnitCost <= 0 || line.UnitCost > 9999999999999999.99m) throw new ArgumentException("Đơn giá nhập không hợp lệ.");
            decimal total = checked(line.UnitCost * line.Quantity);
            if (total > 9999999999999999.99m) throw new ArgumentException("Thành tiền dòng nhập vượt giới hạn lưu trữ.");
        }
        dao.LapPhieuNhap(draft);
    }

    private static string ChuanHoa(string value, string label)
    {
        string result = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (result.Length == 0) throw new ArgumentException($"{label} không được để trống.");
        return result;
    }
}
