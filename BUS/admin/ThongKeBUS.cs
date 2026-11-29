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
}
