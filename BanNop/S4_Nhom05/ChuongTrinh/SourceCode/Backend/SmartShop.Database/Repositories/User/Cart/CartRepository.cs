using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.User.Cart;

public sealed class CartRepository(SqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<CartLine>> GetAsync(string customerCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT d.MaGioHang,d.MaSP,s.TenSP,d.SoLuong,s.GiaBan
            FROM dbo.GIO_HANG g JOIN dbo.CHI_TIET_GIO_HANG d ON d.MaGioHang=g.MaGioHang
            JOIN dbo.SAN_PHAM s ON s.MaSP=d.MaSP
            WHERE g.MaKH=@MaKH ORDER BY s.TenSP;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        var lines = new List<CartLine>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            lines.Add(new(reader.GetString(0).Trim(), reader.GetString(1).Trim(), reader.GetString(2), reader.GetInt32(3), reader.GetDecimal(4)));
        return lines;
    }

    public async Task SetQuantityAsync(string customerCode, string productCode, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Số lượng phải lớn hơn 0.");
        const string sql = """
            SET XACT_ABORT ON;
            UPDATE d SET SoLuong=@SoLuong FROM dbo.CHI_TIET_GIO_HANG d
            INNER JOIN dbo.GIO_HANG g ON g.MaGioHang=d.MaGioHang
            WHERE g.MaKH=@MaKH AND d.MaSP=@MaSP;
            IF @@ROWCOUNT=0 THROW 50003, 'Không tìm thấy dòng sản phẩm trong giỏ.', 1;
            UPDATE dbo.GIO_HANG SET NgayCapNhat=GETDATE() WHERE MaKH=@MaKH;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        command.Parameters.Add("@MaSP", SqlDbType.Char, 8).Value = productCode;
        command.Parameters.Add("@SoLuong", SqlDbType.Int).Value = quantity;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record CartLine(string MaGioHang, string MaSP, string TenSP, int SoLuong, decimal GiaBan);
