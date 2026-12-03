using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.BUS;

public sealed class ThongKeBUS(IThongKeDAO repository)
{
    public ThongKeBanHangDTO ThongKeBanHang(BoLocThoiGianThongKe boLoc)
    {
        var khoang = XuLyKyThongKe.ChuyenThanhKhoang(boLoc);
        return ThongKeBanHang(khoang.TuNgay, khoang.DenTruocNgay);
    }

    public ThongKeBanHangDTO ThongKeBanHang(DateTime from, DateTime to)
    {
        if (from >= to) throw new ArgumentException("Khoảng thời gian báo cáo không hợp lệ.");
        return repository.ThongKeBanHang(from, to);
    }
    public List<DoanhThuThangDTO> DoanhThuTheoNam(int year)
    {
        var range = XuLyKyThongKe.ChuyenThanhKhoang(new BoLocThoiGianThongKe { Ky = KyThongKe.Nam, Nam = year });
        var revenueByMonth = repository.DoanhThuTheoThang(range.TuNgay, range.DenTruocNgay)
            .ToDictionary(point => point.Month, point => point.Revenue);
        return Enumerable.Range(1, 12)
            .Select(month => new DoanhThuThangDTO(month, revenueByMonth.GetValueOrDefault(month)))
            .ToList();
    }

    public List<XepHangNhanVienDTO> XepHangNhanVien(DateTime from, DateTime to)
    {
        if (from >= to) throw new ArgumentException("Khoảng thời gian xếp hạng không hợp lệ.");
        return repository.XepHangNhanVien(from, to);
    }

    public ThongKePhanTichDTO ThongKePhanTich(BoLocThoiGianThongKe boLoc)
    {
        var range = XuLyKyThongKe.ChuyenThanhKhoang(boLoc);
        return repository.ThongKePhanTich(range.TuNgay, range.DenTruocNgay);
    }

    public ThongKeKhachHangDTO ThongKeKhachHang(BoLocThoiGianThongKe boLoc)
    {
        var range = XuLyKyThongKe.ChuyenThanhKhoang(boLoc);
        return repository.ThongKeKhachHang(range.TuNgay, range.DenTruocNgay);
    }
}
