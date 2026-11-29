using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.Admin.Orders;

public sealed class OrderRepository(SqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<AdminOrderSummary>> GetByStatusAsync(string? status, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT MaDH,MaKH,NgayLap,TrangThai,PhuongThucThanhToan,TrangThaiThanhToan,TongTien,NgayYeuCauHuy FROM dbo.DON_HANG WHERE @Status IS NULL OR TrangThai=@Status ORDER BY NgayLap DESC;";
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Status", SqlDbType.NVarChar, 40).Value = string.IsNullOrWhiteSpace(status) ? DBNull.Value : status.Trim();
        var orders = new List<AdminOrderSummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) orders.Add(new(reader.GetString(0).Trim(), reader.GetString(1).Trim(), reader.GetDateTime(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetDecimal(6), reader.IsDBNull(7) ? null : reader.GetDateTime(7)));
        return orders;
    }

    public async Task ConfirmTransferAndApproveAsync(string orderCode, string employeeCode, string bankReference, decimal verifiedAmount, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            DECLARE @total DECIMAL(18,2);
            SELECT @total=TongTien FROM dbo.DON_HANG WITH(UPDLOCK,HOLDLOCK)
            WHERE MaDH=@MaDH AND TrangThai=N'Chờ duyệt' AND PhuongThucThanhToan=N'Chuyển khoản' AND TrangThaiThanhToan=N'Chưa thu' AND NgayYeuCauHuy IS NULL;
            IF @total IS NULL OR @total<>@VerifiedAmount THROW 50005, 'Đơn hoặc số tiền đối chiếu không hợp lệ.', 1;
            UPDATE dbo.DON_HANG SET TrangThai=N'Đã duyệt',TrangThaiThanhToan=N'Đã thu',MaGiaoDichNganHang=@Reference,NgayXacNhanThu=GETDATE(),MaNVXacNhanThu=@MaNV WHERE MaDH=@MaDH;
            COMMIT TRANSACTION;
            """;
        if (string.IsNullOrWhiteSpace(bankReference)) throw new ArgumentException("Mã giao dịch ngân hàng là bắt buộc.", nameof(bankReference));
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaDH", SqlDbType.Char, 8).Value = orderCode;
        command.Parameters.Add("@MaNV", SqlDbType.Char, 8).Value = employeeCode;
        command.Parameters.Add("@Reference", SqlDbType.VarChar, 80).Value = bankReference.Trim();
        command.Parameters.Add(new SqlParameter("@VerifiedAmount", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = verifiedAmount });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DispatchAsync(string orderCode, string warehouseCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            IF NOT EXISTS(SELECT 1 FROM dbo.DON_HANG WITH(UPDLOCK,HOLDLOCK) WHERE MaDH=@MaDH AND TrangThai=N'Đã duyệt' AND (PhuongThucThanhToan=N'COD' OR TrangThaiThanhToan=N'Đã thu'))
                THROW 50006,'Đơn chưa đủ điều kiện xuất giao.',1;
            IF EXISTS(
                SELECT 1 FROM dbo.CHI_TIET_DON_HANG d
                LEFT JOIN dbo.TON_KHO t WITH(UPDLOCK,HOLDLOCK) ON t.MaSP=d.MaSP AND t.MaKho=@MaKho
                WHERE d.MaDH=@MaDH AND COALESCE(t.SoLuongTon,0)<d.SoLuongDat)
                THROW 50007,'Tồn kho tại kho đã chọn không đủ.',1;
            UPDATE t SET t.SoLuongTon=t.SoLuongTon-d.SoLuongDat
            FROM dbo.TON_KHO t INNER JOIN dbo.CHI_TIET_DON_HANG d ON d.MaSP=t.MaSP
            WHERE d.MaDH=@MaDH AND t.MaKho=@MaKho;
            UPDATE dbo.DON_HANG SET TrangThai=N'Đang giao' WHERE MaDH=@MaDH AND TrangThai=N'Đã duyệt';
            COMMIT TRANSACTION;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaDH", SqlDbType.Char, 8).Value = orderCode;
        command.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = warehouseCode;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ConfirmCodDeliveryAsync(string orderCode, string employeeCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            DECLARE @total DECIMAL(18,2);
            SELECT @total=TongTien FROM dbo.DON_HANG WITH(UPDLOCK,HOLDLOCK)
            WHERE MaDH=@MaDH AND TrangThai=N'Đang giao' AND PhuongThucThanhToan=N'COD' AND TrangThaiThanhToan=N'Chưa thu';
            IF @total IS NULL THROW 50008,'Chỉ xác nhận thu COD khi giao thành công cho đơn đủ điều kiện.',1;
            UPDATE dbo.DON_HANG SET TrangThai=N'Hoàn thành',TrangThaiThanhToan=N'Đã thu',NgayXacNhanThu=GETDATE(),MaNVXacNhanThu=@MaNV WHERE MaDH=@MaDH;
            DECLARE @next INT;
            SELECT @next=COALESCE(MAX(TRY_CONVERT(INT,RIGHT(MaHoaDon,6))),0)+1 FROM dbo.HOA_DON WITH(UPDLOCK,HOLDLOCK) WHERE MaHoaDon LIKE 'HD______';
            IF @next>999999 THROW 50010,'Đã hết dải mã hóa đơn.',1;
            DECLARE @invoice CHAR(8)='HD'+RIGHT('000000'+CONVERT(VARCHAR(6),@next),6);
            INSERT dbo.HOA_DON(MaHoaDon,MaDH,MaNV,NgayLapHoaDon,TongTienHoaDon,TrangThai)
            VALUES(@invoice,@MaDH,@MaNV,GETDATE(),@total,N'Hoàn thành');
            COMMIT TRANSACTION;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaDH", SqlDbType.Char, 8).Value = orderCode;
        command.Parameters.Add("@MaNV", SqlDbType.Char, 8).Value = employeeCode;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task CompleteTransferDeliveryAsync(string orderCode, string employeeCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
            BEGIN TRANSACTION;
            DECLARE @total DECIMAL(18,2);
            SELECT @total=TongTien FROM dbo.DON_HANG WITH(UPDLOCK,HOLDLOCK)
            WHERE MaDH=@MaDH AND TrangThai=N'Đang giao' AND PhuongThucThanhToan=N'Chuyển khoản' AND TrangThaiThanhToan=N'Đã thu';
            IF @total IS NULL THROW 50011,'Đơn chuyển khoản chưa đủ điều kiện hoàn thành.',1;
            UPDATE dbo.DON_HANG SET TrangThai=N'Hoàn thành' WHERE MaDH=@MaDH;
            DECLARE @next INT;
            SELECT @next=COALESCE(MAX(TRY_CONVERT(INT,RIGHT(MaHoaDon,6))),0)+1 FROM dbo.HOA_DON WITH(UPDLOCK,HOLDLOCK) WHERE MaHoaDon LIKE 'HD______';
            IF @next>999999 THROW 50012,'Đã hết dải mã hóa đơn.',1;
            DECLARE @invoice CHAR(8)='HD'+RIGHT('000000'+CONVERT(VARCHAR(6),@next),6);
            INSERT dbo.HOA_DON(MaHoaDon,MaDH,MaNV,NgayLapHoaDon,TongTienHoaDon,TrangThai)
            VALUES(@invoice,@MaDH,@MaNV,GETDATE(),@total,N'Hoàn thành');
            COMMIT TRANSACTION;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaDH", SqlDbType.Char, 8).Value = orderCode;
        command.Parameters.Add("@MaNV", SqlDbType.Char, 8).Value = employeeCode;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record AdminOrderSummary(string MaDH, string MaKH, DateTime NgayLap, string TrangThai, string PhuongThucThanhToan, string TrangThaiThanhToan, decimal TongTien, DateTime? NgayYeuCauHuy);
