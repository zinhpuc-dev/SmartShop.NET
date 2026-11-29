using SmartShop.Database.Persistence;

try
{
    var connections = SqlConnectionFactory.FromEnvironment();
    if (!await connections.CanConnectAsync()) throw new InvalidOperationException("SQL Server không trả kết quả hợp lệ.");
    Console.WriteLine("Kết nối SQL Server thành công.");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Kết nối SQL Server thất bại: {exception.Message}");
    return 1;
}
