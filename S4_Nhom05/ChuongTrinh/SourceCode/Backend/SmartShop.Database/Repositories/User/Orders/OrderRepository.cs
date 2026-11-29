using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.User.Orders;

public sealed class OrderRepository(SqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<CustomerOrder>> GetHistoryAsync(string customerCode, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT MaDH,NgayLap,TrangThai,PhuongThucThanhToan,TrangThaiThanhToan,TongTien,NgayYeuCauHuy FROM dbo.DON_HANG WHERE MaKH=@MaKH ORDER BY NgayLap DESC;";
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        var orders = new List<CustomerOrder>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            orders.Add(new(reader.GetString(0).Trim(), reader.GetDateTime(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetDecimal(5), reader.IsDBNull(6) ? null : reader.GetDateTime(6)));
        return orders;
    }

    public async Task RequestCancellationAsync(string customerCode, string orderCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            DECLARE @method VARCHAR(20) COLLATE Latin1_General_100_CI_AS_SC_UTF8;
            SELECT @method=PhuongThucThanhToan FROM dbo.DON_HANG WITH(UPDLOCK,HOLDLOCK)
            WHERE MaDH=@MaDH AND MaKH=@MaKH AND TrangThai=N'Chờ duyệt' AND TrangThaiThanhToan=N'Chưa thu';
            IF @method IS NULL THROW 50004, 'Đơn không còn đủ điều kiện yêu cầu hủy.', 1;
            UPDATE dbo.DON_HANG SET TrangThai=CASE WHEN @method='COD' THEN N'Đã hủy' ELSE TrangThai END,
            NgayYeuCauHuy=CASE WHEN @method=N'Chuyển khoản' THEN GETDATE() ELSE NULL END
            WHERE MaDH=@MaDH;
            COMMIT TRANSACTION;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        command.Parameters.Add("@MaDH", SqlDbType.Char, 8).Value = orderCode;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record CustomerOrder(string MaDH, DateTime NgayLap, string TrangThai, string PhuongThucThanhToan, string TrangThaiThanhToan, decimal TongTien, DateTime? NgayYeuCauHuy);
