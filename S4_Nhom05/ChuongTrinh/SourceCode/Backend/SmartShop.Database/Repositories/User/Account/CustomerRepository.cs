using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Database.Persistence;

namespace SmartShop.Database.Repositories.User.Account;

public sealed class CustomerRepository(SqlConnectionFactory connections)
{
    public async Task<CustomerProfile?> GetProfileAsync(string customerCode, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT MaKH,HoTen,SDT,DiaChi,Email FROM dbo.KHACH_HANG WHERE MaKH=@MaKH;";
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new(reader.GetString(0).Trim(), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4));
    }

    public async Task UpdateProfileAsync(string customerCode, string fullName, string phone, string address, string? email, CancellationToken cancellationToken = default)
    {
        const string sql = "UPDATE dbo.KHACH_HANG SET HoTen=@HoTen,SDT=@SDT,DiaChi=@DiaChi,Email=@Email WHERE MaKH=@MaKH; IF @@ROWCOUNT<>1 THROW 50009,'Không tìm thấy khách hàng cần cập nhật.',1;";
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@MaKH", SqlDbType.Char, 8).Value = customerCode;
        command.Parameters.Add("@HoTen", SqlDbType.NVarChar, 150).Value = fullName.Trim();
        command.Parameters.Add("@SDT", SqlDbType.VarChar, 20).Value = phone.Trim();
        command.Parameters.Add("@DiaChi", SqlDbType.NVarChar, 300).Value = address.Trim();
        command.Parameters.Add("@Email", SqlDbType.VarChar, 255).Value = string.IsNullOrWhiteSpace(email) ? DBNull.Value : email.Trim();
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed record CustomerProfile(string MaKH, string HoTen, string SDT, string DiaChi, string? Email);
