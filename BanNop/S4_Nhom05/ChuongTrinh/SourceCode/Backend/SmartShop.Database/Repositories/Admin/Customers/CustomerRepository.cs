using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.Admin.Customers;

public sealed class CustomerRepository(SqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<CustomerSummary>> SearchAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT MaKH,HoTen,SDT,DiaChi,Email FROM dbo.KHACH_HANG WHERE @Search IS NULL OR HoTen LIKE '%'+@Search+'%' OR Email LIKE '%'+@Search+'%' OR SDT LIKE '%'+@Search+'%' ORDER BY HoTen;";
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Search", SqlDbType.NVarChar, 150).Value = string.IsNullOrWhiteSpace(search) ? DBNull.Value : search.Trim();
        var customers = new List<CustomerSummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) customers.Add(new(reader.GetString(0).Trim(), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
        return customers;
    }
}

public sealed record CustomerSummary(string MaKH, string HoTen, string SDT, string DiaChi, string? Email);
