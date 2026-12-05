using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Security;
using SmartShop.Business.Services;

// Mục đích: Truy cập tài khoản trong SQL Server.
namespace SmartShop.Data;

public sealed class SqlAccountRepository(string connectionString) : IAccountRepository
{
    // Giải thích: Kiểm tra tài khoản và hồ sơ khách còn hoạt động.
    public bool IsAccountActive(int accountId)
    {
        const string sql = """
            SELECT CONVERT(BIT, CASE WHEN ua.IsActive = 1 AND (ua.CustomerId IS NULL OR c.Status = N'Hoạt động') THEN 1 ELSE 0 END)
            FROM dbo.UserAccounts ua LEFT JOIN dbo.Customers c ON c.CustomerId = ua.CustomerId
            WHERE ua.UserAccountId = @Id;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", accountId);
        connection.Open();
        return command.ExecuteScalar() is true;
    }

    // Giải thích: Tìm tài khoản theo email và đọc hash mật khẩu.
    public Account? FindByEmail(string email)
    {
        const string sql = """
            SELECT TOP (1) ua.UserAccountId,
                   COALESCE(c.FullName, N'Admin') AS FullName,
                   ua.Email, r.RoleName, ua.PasswordHash, COALESCE(c.Phone, '') AS Phone
            FROM dbo.UserAccounts AS ua
            INNER JOIN dbo.Roles AS r ON r.RoleId = ua.RoleId
            LEFT JOIN dbo.Customers AS c ON c.CustomerId = ua.CustomerId
            WHERE LOWER(ua.Email) = @Email
              AND ua.IsActive = 1
              AND (ua.CustomerId IS NULL OR c.Status = N'Hoạt động');
            """;

        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Email", AuthenticationService.NormalizeEmail(email));
        connection.Open();

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        var encodedHash = reader.GetString(4);
        if (!PasswordSecurity.TryReadIdentityV3Hash(encodedHash, out var salt, out var hash))
            return null;

        return new Account(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            salt,
            hash,
            reader.GetString(5));
    }

    // Giải thích: Tạo khách hàng và tài khoản trong cùng giao dịch SQL.
    public bool TryAdd(Account account)
    {
        const string insertCustomerSql = """
            INSERT dbo.Customers (CustomerCode, FullName, Email, Phone)
            VALUES (@CustomerCode, @FullName, @Email, @Phone);
            SELECT CONVERT(INT, SCOPE_IDENTITY());
            """;
        const string insertAccountSql = """
            INSERT dbo.UserAccounts (RoleId, CustomerId, Email, PasswordHash, IsActive)
            SELECT RoleId, @CustomerId, @Email, @PasswordHash, 1
            FROM dbo.Roles WHERE RoleName = @RoleName;
            IF @@ROWCOUNT = 0 THROW 50001, 'Customer role was not found.', 1;
            """;

        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            using var customerCommand = new SqlCommand(insertCustomerSql, connection, transaction);
            customerCommand.Parameters.AddWithValue("@CustomerCode", "KH" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant());
            customerCommand.Parameters.AddWithValue("@FullName", account.FullName);
            customerCommand.Parameters.AddWithValue("@Email", AuthenticationService.NormalizeEmail(account.Email));
            customerCommand.Parameters.AddWithValue("@Phone", account.Phone);
            var customerId = (int)customerCommand.ExecuteScalar()!;

            using var accountCommand = new SqlCommand(insertAccountSql, connection, transaction);
            accountCommand.Parameters.AddWithValue("@CustomerId", customerId);
            accountCommand.Parameters.AddWithValue("@Email", AuthenticationService.NormalizeEmail(account.Email));
            accountCommand.Parameters.AddWithValue("@RoleName", AccountRoles.Customer);
            accountCommand.Parameters.AddWithValue("@PasswordHash", PasswordSecurity.ToIdentityV3Hash(account.PasswordSalt, account.PasswordHash));
            accountCommand.ExecuteNonQuery();
            transaction.Commit();
            return true;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            transaction.Rollback();
            return false;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
