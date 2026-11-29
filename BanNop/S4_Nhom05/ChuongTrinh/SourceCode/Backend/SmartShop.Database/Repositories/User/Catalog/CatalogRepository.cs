using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.User.Catalog;

public sealed class CatalogRepository(SqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<CatalogProduct>> SearchAsync(string? keyword = null, decimal? minPrice = null, decimal? maxPrice = null, bool inStockOnly = false, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT p.MaSP, p.TenSP, p.MoTa, p.GiaBan, p.DonViTinh, p.TrangThai,
                   l.MaLoai, COALESCE(SUM(t.SoLuongTon), 0) AS SoLuongTon
            FROM dbo.SAN_PHAM p
            INNER JOIN dbo.LOAI_SAN_PHAM l ON l.MaLoai = p.MaLoai
            LEFT JOIN dbo.TON_KHO t ON t.MaSP = p.MaSP
            WHERE p.TrangThai = 1 AND l.TrangThai = 1
              AND (@Keyword IS NULL OR p.TenSP LIKE '%' + @Keyword + '%' OR p.MaSP = @Keyword)
              AND (@MinPrice IS NULL OR p.GiaBan >= @MinPrice)
              AND (@MaxPrice IS NULL OR p.GiaBan <= @MaxPrice)
            GROUP BY p.MaSP,p.TenSP,p.MoTa,p.GiaBan,p.DonViTinh,p.TrangThai,l.MaLoai
            HAVING (@InStockOnly = 0 OR COALESCE(SUM(t.SoLuongTon),0) > 0)
            ORDER BY p.TenSP;
            """;
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Keyword", SqlDbType.NVarChar, 200).Value = string.IsNullOrWhiteSpace(keyword) ? DBNull.Value : keyword.Trim();
        command.Parameters.Add("@MinPrice", SqlDbType.Decimal).Value = minPrice.HasValue ? minPrice.Value : DBNull.Value;
        command.Parameters.Add("@MaxPrice", SqlDbType.Decimal).Value = maxPrice.HasValue ? maxPrice.Value : DBNull.Value;
        command.Parameters.Add("@InStockOnly", SqlDbType.Bit).Value = inStockOnly;
        var results = new List<CatalogProduct>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            results.Add(new(reader.GetString(0).Trim(), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetDecimal(3), reader.GetString(4), reader.GetBoolean(5), reader.GetString(6).Trim(), reader.GetInt32(7)));
        return results;
    }
}

public sealed record CatalogProduct(string MaSP, string TenSP, string? MoTa, decimal GiaBan, string DonViTinh, bool TrangThai, string MaLoai, int SoLuongTon);
