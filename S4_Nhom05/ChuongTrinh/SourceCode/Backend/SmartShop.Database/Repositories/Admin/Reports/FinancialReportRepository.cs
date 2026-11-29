using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.Admin.Reports;

public sealed class FinancialReportRepository(SqlConnectionFactory connections)
{
    public async Task<FinancialPeriodSummary> GetPeriodAsync(DateTime fromInclusive, DateTime toExclusive, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            SELECT
              COALESCE((SELECT SUM(h.TongTienHoaDon) FROM dbo.HOA_DON h WHERE h.TrangThai=N'Hoàn thành' AND h.NgayLapHoaDon>=@From AND h.NgayLapHoaDon<@To),0) AS DoanhThu,
              COALESCE((SELECT SUM(ct.ThanhTien) FROM dbo.PHIEU_NHAP pn INNER JOIN dbo.CHI_TIET_PHIEU_NHAP ct ON ct.MaPN=pn.MaPN WHERE pn.NgayNhap>=@From AND pn.NgayNhap<@To),0) AS ChiPhiNhap;
            COMMIT TRANSACTION;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@From", System.Data.SqlDbType.DateTime).Value = fromInclusive;
        command.Parameters.Add("@To", System.Data.SqlDbType.DateTime).Value = toExclusive;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) throw new InvalidOperationException("Không đọc được số liệu kỳ báo cáo.");
        var revenue = reader.GetDecimal(0);
        var purchaseCost = reader.GetDecimal(1);
        return new(fromInclusive, toExclusive, revenue, purchaseCost, revenue - purchaseCost);
    }
}

public sealed record FinancialPeriodSummary(DateTime FromInclusive, DateTime ToExclusive, decimal Revenue, decimal PurchaseCost, decimal Difference);
