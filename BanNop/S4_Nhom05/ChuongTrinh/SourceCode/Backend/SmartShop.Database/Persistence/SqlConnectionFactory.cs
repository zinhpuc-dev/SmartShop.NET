using Microsoft.Data.SqlClient;

namespace SmartShop.Database.Persistence;

/// <summary>Creates SQL Server connections. Configure SMARTSHOP_CONNECTION_STRING outside source control.</summary>
public sealed class SqlConnectionFactory(string connectionString)
{
    public static SqlConnectionFactory FromEnvironment()
    {
        var value = Environment.GetEnvironmentVariable("SMARTSHOP_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__SmartShop");
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("Chưa cấu hình SMARTSHOP_CONNECTION_STRING.");
        return new SqlConnectionFactory(value);
    }

    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT 1", connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }
}
