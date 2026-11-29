using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.Admin.Products;

public sealed class ProductRepository(SqlConnectionFactory connections)
{
    public async Task<string> CreateAsync(NewProduct product, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            IF NOT EXISTS(SELECT 1 FROM dbo.LOAI_SAN_PHAM WHERE MaLoai=@MaLoai AND TrangThai=1)
                THROW 50015, 'Loại sản phẩm không tồn tại hoặc đang ngừng hoạt động.', 1;
            DECLARE @next INT;
            SELECT @next = COALESCE(MAX(TRY_CONVERT(INT, RIGHT(MaSP, 6))), 0) + 1
            FROM dbo.SAN_PHAM WITH (UPDLOCK, HOLDLOCK)
            WHERE MaSP LIKE 'SP______';
            DECLARE @code CHAR(8) = 'SP' + RIGHT('000000' + CONVERT(VARCHAR(6), @next), 6);
            INSERT dbo.SAN_PHAM(MaSP,MaLoai,TenSP,MoTa,DonViTinh,GiaNiemYet,GiaBan,TrangThai)
            VALUES(@code,@MaLoai,@TenSP,@MoTa,@DonViTinh,@GiaNiemYet,@GiaBan,@TrangThai);
            INSERT dbo.TON_KHO(MaKho,MaSP,SoLuongTon) SELECT MaKho,@code,0 FROM dbo.KHO WHERE MaKho=@MaKho;
            IF @@ROWCOUNT <> 1 THROW 50001, 'Không tìm thấy kho nhận tồn ban đầu.', 1;
            COMMIT TRANSACTION;
            SELECT @code;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaLoai", SqlDbType.Char, 6).Value = product.MaLoai;
        command.Parameters.Add("@TenSP", SqlDbType.NVarChar, 200).Value = product.TenSP.Trim();
        command.Parameters.Add("@MoTa", SqlDbType.NVarChar, -1).Value = (object?)product.MoTa ?? DBNull.Value;
        command.Parameters.Add("@DonViTinh", SqlDbType.NVarChar, 30).Value = product.DonViTinh.Trim();
        command.Parameters.Add(new SqlParameter("@GiaNiemYet", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = product.GiaNiemYet });
        command.Parameters.Add(new SqlParameter("@GiaBan", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = product.GiaBan });
        command.Parameters.Add("@TrangThai", SqlDbType.Bit).Value = product.TrangThai;
        command.Parameters.Add("@MaKho", SqlDbType.Char, 6).Value = product.MaKho;
        return ((string?)await command.ExecuteScalarAsync(cancellationToken))?.Trim() ?? throw new DataException("Không nhận được mã sản phẩm vừa tạo.");
    }
}

public sealed record NewProduct(string MaLoai, string TenSP, string? MoTa, string DonViTinh, decimal GiaNiemYet, decimal GiaBan, bool TrangThai, string MaKho);
