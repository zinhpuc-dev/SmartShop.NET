using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.Admin.Inventory;

public sealed class InventoryRepository(SqlConnectionFactory connections)
{
    public async Task<int?> GetStockAsync(string warehouseCode, string productCode, CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT SoLuongTon FROM dbo.TON_KHO WHERE MaKho=@MaKho AND MaSP=@MaSP;", connection);
        command.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = warehouseCode;
        command.Parameters.Add("@MaSP", SqlDbType.Char, 8).Value = productCode;
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToInt32(value);
    }

    public async Task SetCountedStockAsync(string warehouseCode, string productCode, int expectedQuantity, int countedQuantity, CancellationToken cancellationToken = default)
    {
        if (countedQuantity < 0) throw new ArgumentOutOfRangeException(nameof(countedQuantity), "Số kiểm kê không được âm.");
        const string sql = """
            SET XACT_ABORT ON;
            DECLARE @current INT;
            SELECT @current=SoLuongTon FROM dbo.TON_KHO WITH(UPDLOCK,HOLDLOCK) WHERE MaKho=@MaKho AND MaSP=@MaSP;
            IF @current IS NULL THROW 50013,'Không tìm thấy sản phẩm tại kho.',1;
            IF @current<>@Expected THROW 50014,'Số tồn đã đổi trong khi kiểm kê; hãy tải lại trước khi cập nhật.',1;
            UPDATE dbo.TON_KHO SET SoLuongTon=@Counted WHERE MaKho=@MaKho AND MaSP=@MaSP;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            await using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = warehouseCode;
            command.Parameters.Add("@MaSP", SqlDbType.Char, 8).Value = productCode;
            command.Parameters.Add("@Expected", SqlDbType.Int).Value = expectedQuantity;
            command.Parameters.Add("@Counted", SqlDbType.Int).Value = countedQuantity;
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    public async Task RecordReceiptAsync(NewReceipt receipt, CancellationToken cancellationToken = default)
    {
        if (receipt.Lines.Count == 0) throw new ArgumentException("Phiếu nhập cần ít nhất một dòng sản phẩm.", nameof(receipt));
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            const string nextCodeSql = "SELECT COALESCE(MAX(TRY_CONVERT(INT,RIGHT(MaPN,6))),0)+1 FROM dbo.PHIEU_NHAP WITH(UPDLOCK,HOLDLOCK) WHERE MaPN LIKE 'PN______';";
            await using var nextCode = new SqlCommand(nextCodeSql, connection, transaction);
            var number = Convert.ToInt32(await nextCode.ExecuteScalarAsync(cancellationToken));
            if (number > 999999) throw new InvalidOperationException("Đã hết dải mã phiếu nhập.");
            var receiptCode = $"PN{number:000000}";

            await using (var header = new SqlCommand("INSERT dbo.PHIEU_NHAP(MaPN,MaNCC,MaKho,NgayNhap) VALUES(@MaPN,@MaNCC,@MaKho,GETDATE());", connection, transaction))
            {
                header.Parameters.Add("@MaPN", SqlDbType.Char, 8).Value = receiptCode;
                header.Parameters.Add("@MaNCC", SqlDbType.Char, 6).Value = receipt.MaNCC;
                header.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = receipt.MaKho;
                await header.ExecuteNonQueryAsync(cancellationToken);
            }

            foreach (var line in receipt.Lines)
            {
                if (line.SoLuongNhap <= 0 || line.DonGiaNhap < 0) throw new ArgumentOutOfRangeException(nameof(receipt), "Số lượng phải lớn hơn 0, giá nhập không âm.");
                await using var detail = new SqlCommand("INSERT dbo.CHI_TIET_PHIEU_NHAP(MaPN,MaSP,SoLuongNhap,DonGiaNhap,ThanhTien) VALUES(@MaPN,@MaSP,@SoLuong,@DonGia,@SoLuong*@DonGia); UPDATE dbo.TON_KHO WITH(UPDLOCK,HOLDLOCK) SET SoLuongTon=SoLuongTon+@SoLuong WHERE MaKho=@MaKho AND MaSP=@MaSP; IF @@ROWCOUNT<>1 THROW 50002,'Chưa có tồn kho cho sản phẩm tại kho đã chọn.',1;", connection, transaction);
                detail.Parameters.Add("@MaPN", SqlDbType.Char, 8).Value = receiptCode;
                detail.Parameters.Add("@MaSP", SqlDbType.Char, 8).Value = line.MaSP;
                detail.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = receipt.MaKho;
                detail.Parameters.Add("@SoLuong", SqlDbType.Int).Value = line.SoLuongNhap;
                detail.Parameters.Add(new SqlParameter("@DonGia", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = line.DonGiaNhap });
                await detail.ExecuteNonQueryAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }
}

public sealed record NewReceipt(string MaNCC, string MaKho, IReadOnlyList<NewReceiptLine> Lines);
public sealed record NewReceiptLine(string MaSP, int SoLuongNhap, decimal DonGiaNhap);
