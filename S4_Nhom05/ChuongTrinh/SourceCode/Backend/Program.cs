using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins("http://127.0.0.1:5173", "http://localhost:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));


app.MapPost("/api/auth/register", async (RegisterRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Database connection is not configured.", statusCode: 503);
    var name = request.Name.Trim();
    var email = request.Email.Trim().ToLowerInvariant();
    var phone = request.Phone.Trim();
    if (name.Length is < 2 or > 120 || email.Length > 254 || !email.Contains('@') || phone.Length is < 7 or > 20 || request.Password.Length < 8)
        return Results.BadRequest(new { message = "Enter a valid name, email, phone number, and a password of at least 8 characters." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var exists = new SqlCommand("SELECT COUNT(*) FROM dbo.Customers WITH (UPDLOCK, HOLDLOCK) WHERE Email=@Email;", connection, transaction);
        exists.Parameters.AddWithValue("@Email", email);
        if (Convert.ToInt32(await exists.ExecuteScalarAsync(cancellationToken)) > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.Conflict(new { message = "This email already exists in imported customer records. Use another email; imported sample customers do not have login credentials." });
        }
        var nextNumber = new SqlCommand("SELECT ISNULL(MAX(TRY_CONVERT(int, SUBSTRING(CustomerCode, 3, 18))), 0) + 1 FROM dbo.Customers WITH (UPDLOCK, HOLDLOCK);", connection, transaction);
        var customerCode = "KH" + Convert.ToInt32(await nextNumber.ExecuteScalarAsync(cancellationToken)).ToString("D3");
        var insertCustomer = new SqlCommand("INSERT dbo.Customers(CustomerCode,FullName,Email,Phone,Status) OUTPUT INSERTED.CustomerId VALUES(@Code,@Name,@Email,@Phone,N'Ho\u1ea1t \u0111\u1ed9ng');", connection, transaction);
        insertCustomer.Parameters.AddWithValue("@Code", customerCode);
        insertCustomer.Parameters.AddWithValue("@Name", name);
        insertCustomer.Parameters.AddWithValue("@Email", email);
        insertCustomer.Parameters.AddWithValue("@Phone", phone);
        var customerId = Convert.ToInt32(await insertCustomer.ExecuteScalarAsync(cancellationToken));
        var hash = new Microsoft.AspNetCore.Identity.PasswordHasher<string>().HashPassword(email, request.Password);
        var insertAccount = new SqlCommand("INSERT dbo.UserAccounts(RoleId,CustomerId,Email,PasswordHash) SELECT RoleId,@CustomerId,@Email,@Hash FROM dbo.Roles WHERE RoleName='Customer';", connection, transaction);
        insertAccount.Parameters.AddWithValue("@CustomerId", customerId);
        insertAccount.Parameters.AddWithValue("@Email", email);
        insertAccount.Parameters.AddWithValue("@Hash", hash);
        if (await insertAccount.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.Problem("Customer role is missing from the database.", statusCode: 500);
        }
        await transaction.CommitAsync(cancellationToken);
        return Results.Created($"/api/customers/{customerCode}", new { code = customerCode, name, email, phone, active = true });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot register customer account");
        return Results.Problem("Could not create the customer account in the database.", statusCode: 503);
    }
});

app.MapPost("/api/auth/login", async (LoginRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Database connection is not configured.", statusCode: 503);
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT c.CustomerCode,c.FullName,c.Email,c.Phone,c.Status,a.PasswordHash,a.IsActive FROM dbo.UserAccounts a INNER JOIN dbo.Customers c ON c.CustomerId=a.CustomerId INNER JOIN dbo.Roles r ON r.RoleId=a.RoleId WHERE a.Email=@Email AND r.RoleName='Customer';", connection);
        command.Parameters.AddWithValue("@Email", request.Email.Trim().ToLowerInvariant());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || !reader.GetBoolean(6)) return Results.Unauthorized();
        var code = reader.GetString(0).Trim();
        var name = reader.GetString(1);
        var email = reader.GetString(2);
        var phone = reader.GetString(3);
        var status = reader.GetString(4);
        var hash = reader.GetString(5);
        await reader.DisposeAsync();
        var verification = new Microsoft.AspNetCore.Identity.PasswordHasher<string>().VerifyHashedPassword(email, hash, request.Password);
        if (verification == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed || status != "Ho\u1ea1t \u0111\u1ed9ng") return Results.Unauthorized();
        await using var update = new SqlCommand("UPDATE dbo.UserAccounts SET LastLoginAt=SYSUTCDATETIME() WHERE Email=@Email;", connection);
        update.Parameters.AddWithValue("@Email", email);
        await update.ExecuteNonQueryAsync(cancellationToken);
        return Results.Ok(new { code, name, email, phone, active = true });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot authenticate customer account");
        return Results.Problem("Could not authenticate against the database.", statusCode: 503);
    }
});

app.MapGet("/api/products", async (IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = Environment.GetEnvironmentVariable("SMARTSHOP_CONNECTION_STRING")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__SmartShop")
        ?? config.GetConnectionString("SmartShop");
    if (string.IsNullOrWhiteSpace(connectionString))
        return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);

    const string sql = """
        SELECT p.ProductCode, p.ProductName, p.Description, p.SalePrice, p.CostPrice,
               c.CategoryName, p.StockQuantity, p.ImageUrl
        FROM dbo.Products p
        INNER JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
        WHERE p.IsActive = 1 AND c.IsActive = 1
        ORDER BY p.ProductName;
        """;
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var products = new List<object>();
        while (await reader.ReadAsync(cancellationToken))
            products.Add(new { id = reader.GetString(0).Trim(), name = reader.GetString(1), desc = reader.IsDBNull(2) ? "" : reader.GetString(2), price = reader.GetDecimal(3), cost = reader.GetDecimal(4), cat = reader.GetString(5), stock = reader.GetInt32(6), image = reader.IsDBNull(7) ? null : reader.GetString(7) });
        return Results.Ok(products);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot load products from SQL Server");
        return Results.Problem("Không tải được sản phẩm. Hãy kiểm tra đã chạy hai script database theo hướng dẫn.", statusCode: 503);
    }
});

app.MapPost("/api/products", async (SaveProductRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (!IsValidProduct(request)) return Results.BadRequest(new { message = "Thông tin sản phẩm hoặc giá không hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var command = new SqlCommand("IF NOT EXISTS(SELECT 1 FROM dbo.Categories WHERE CategoryName=@Category) INSERT dbo.Categories(CategoryName) VALUES(@Category); DECLARE @CategoryId int=(SELECT CategoryId FROM dbo.Categories WHERE CategoryName=@Category); DECLARE @Number int=NEXT VALUE FOR dbo.ProductCodeSequence; DECLARE @Code char(8)='SP'+RIGHT('000000'+CONVERT(varchar(6),@Number),6); INSERT dbo.Products(ProductCode,CategoryId,ProductName,Description,SalePrice,CostPrice,ImageUrl) OUTPUT INSERTED.ProductCode VALUES(@Code,@CategoryId,@Name,@Description,@Price,@Cost,@Image);", connection, transaction);
        AddProductParameters(command, request);
        var code = ((string)(await command.ExecuteScalarAsync(cancellationToken) ?? throw new InvalidOperationException("Không tạo được mã sản phẩm."))).Trim();
        await transaction.CommitAsync(cancellationToken);
        return Results.Created($"/api/products/{code}", new { id = code });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot create product in SQL Server");
        return Results.Problem("Không tạo được sản phẩm trong database.", statusCode: 503);
    }
});

app.MapPut("/api/products/{code}", async (string code, SaveProductRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (!IsValidProduct(request)) return Results.BadRequest(new { message = "Thông tin sản phẩm hoặc giá không hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var command = new SqlCommand("IF NOT EXISTS(SELECT 1 FROM dbo.Categories WHERE CategoryName=@Category) INSERT dbo.Categories(CategoryName) VALUES(@Category); UPDATE p SET CategoryId=c.CategoryId, ProductName=@Name, Description=@Description, SalePrice=@Price, CostPrice=@Cost, ImageUrl=@Image, UpdatedAt=SYSUTCDATETIME() FROM dbo.Products p CROSS JOIN dbo.Categories c WHERE p.ProductCode=@Code AND c.CategoryName=@Category; SELECT @@ROWCOUNT;", connection, transaction);
        AddProductParameters(command, request);
        command.Parameters.AddWithValue("@Code", code);
        var affected = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        if (affected == 0) { await transaction.RollbackAsync(cancellationToken); return Results.NotFound(); }
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { id = code });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot update product in SQL Server");
        return Results.Problem("Không cập nhật được sản phẩm trong database.", statusCode: 503);
    }
});

app.MapGet("/api/customers", async (IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT CustomerCode, FullName, Email, Phone, Status FROM dbo.Customers ORDER BY FullName;", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var customers = new List<object>();
        while (await reader.ReadAsync(cancellationToken))
            customers.Add(new { code = reader.GetString(0).Trim(), name = reader.GetString(1), email = reader.GetString(2), phone = reader.GetString(3), status = reader.GetString(4), active = reader.GetString(4) == "Ho\u1ea1t \u0111\u1ed9ng" });
        return Results.Ok(customers);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot load customers from SQL Server");
        return Results.Problem("Không tải được khách hàng từ database.", statusCode: 503);
    }
});

app.MapGet("/api/addresses", async (string customerCode, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Database connection is not configured.", statusCode: 503);
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        const string sql = "SELECT a.AddressId,a.RecipientName,a.Phone,a.AddressLine,a.Ward,a.District,a.City,a.IsDefault FROM dbo.Addresses a INNER JOIN dbo.Customers c ON c.CustomerId=a.CustomerId WHERE c.CustomerCode=@CustomerCode ORDER BY a.IsDefault DESC,a.CreatedAt DESC;";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@CustomerCode", System.Data.SqlDbType.VarChar, 20).Value = customerCode;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<object>();
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(new { id = reader.GetInt32(0), recipient = reader.GetString(1), phone = reader.GetString(2), line = reader.GetString(3), ward = reader.IsDBNull(4) ? "" : reader.GetString(4), district = reader.GetString(5), city = reader.GetString(6), isDefault = reader.GetBoolean(7) });
        return Results.Ok(rows);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot load customer addresses");
        return Results.Problem("Cannot load addresses from the database.", statusCode: 503);
    }
});

app.MapPost("/api/addresses", async (SaveAddressRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Database connection is not configured.", statusCode: 503);
    if (string.IsNullOrWhiteSpace(request.CustomerCode) || string.IsNullOrWhiteSpace(request.Recipient) || string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Line) || string.IsNullOrWhiteSpace(request.District) || string.IsNullOrWhiteSpace(request.City))
        return Results.BadRequest(new { message = "Complete the recipient, phone, street address, district, and city fields." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var customer = new SqlCommand("SELECT CustomerId FROM dbo.Customers WHERE CustomerCode=@Code AND Status=N'Ho\u1ea1t \u0111\u1ed9ng';", connection, transaction);
        customer.Parameters.AddWithValue("@Code", request.CustomerCode);
        var customerId = await customer.ExecuteScalarAsync(cancellationToken);
        if (customerId is null) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Active customer account was not found." }); }
        if (request.IsDefault)
        {
            var clearDefault = new SqlCommand("UPDATE dbo.Addresses SET IsDefault=0 WHERE CustomerId=@CustomerId;", connection, transaction);
            clearDefault.Parameters.AddWithValue("@CustomerId", customerId);
            await clearDefault.ExecuteNonQueryAsync(cancellationToken);
        }
        var insert = new SqlCommand("INSERT dbo.Addresses(CustomerId,RecipientName,Phone,AddressLine,Ward,District,City,IsDefault) OUTPUT INSERTED.AddressId VALUES(@CustomerId,@Recipient,@Phone,@Line,@Ward,@District,@City,@IsDefault);", connection, transaction);
        insert.Parameters.AddWithValue("@CustomerId", customerId);
        insert.Parameters.AddWithValue("@Recipient", request.Recipient.Trim());
        insert.Parameters.AddWithValue("@Phone", request.Phone.Trim());
        insert.Parameters.AddWithValue("@Line", request.Line.Trim());
        insert.Parameters.AddWithValue("@Ward", (object?)request.Ward?.Trim() ?? DBNull.Value);
        insert.Parameters.AddWithValue("@District", request.District.Trim());
        insert.Parameters.AddWithValue("@City", request.City.Trim());
        insert.Parameters.AddWithValue("@IsDefault", request.IsDefault);
        var id = Convert.ToInt32(await insert.ExecuteScalarAsync(cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return Results.Created($"/api/addresses/{id}", new { id });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot save customer address");
        return Results.Problem("Cannot save the address to the database.", statusCode: 503);
    }
});

app.MapPut("/api/customers/{email}/status", async (string email, ChangeCustomerStatusRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (request.Status is not ("Ho\u1ea1t \u0111\u1ed9ng" or "\u0110ang kh\u00f3a")) return Results.BadRequest(new { message = "Trạng thái khách hàng không hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("UPDATE dbo.Customers SET Status=@Status WHERE Email=@Email; SELECT @@ROWCOUNT;", connection);
        command.Parameters.AddWithValue("@Status", request.Status);
        command.Parameters.AddWithValue("@Email", email);
        var affected = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        return affected == 0 ? Results.NotFound() : Results.Ok(new { email, status = request.Status });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot update customer status");
        return Results.Problem("Không cập nhật được khách hàng trong database.", statusCode: 503);
    }
});

app.MapGet("/api/orders", async (string? customerCode, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    const string sql = """
        SELECT o.OrderCode, c.FullName, c.Email, c.Phone, o.Status, o.PaymentMethod, o.OrderDate,
               COALESCE(SUM(od.Quantity * od.UnitPrice) OVER (PARTITION BY o.OrderId), 0) AS Amount,
               CONCAT_WS(N', ', a.AddressLine, a.Ward, a.District, a.City) AS DeliveryAddress,
               p.ProductCode, p.ProductName, od.Quantity, od.UnitPrice
        FROM dbo.Orders o
        INNER JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
        LEFT JOIN dbo.Addresses a ON a.AddressId = o.AddressId
        LEFT JOIN dbo.OrderDetails od ON od.OrderId = o.OrderId
        LEFT JOIN dbo.Products p ON p.ProductId = od.ProductId
        WHERE (@CustomerCode IS NULL OR c.CustomerCode = @CustomerCode)
        ORDER BY o.OrderDate DESC, o.OrderCode;
        """;
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@CustomerCode", System.Data.SqlDbType.VarChar, 20).Value = (object?)customerCode ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var orders = new Dictionary<string, OrderDto>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync(cancellationToken))
        {
            var code = reader.GetString(0).Trim();
            if (!orders.TryGetValue(code, out var order))
            {
                order = new OrderDto(code, reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetDateTime(6).ToString("dd/MM/yyyy"), reader.GetDecimal(7), reader.IsDBNull(8) ? "" : reader.GetString(8), []);
                orders.Add(code, order);
            }
            if (!reader.IsDBNull(9))
                order.Items.Add(new(reader.GetString(9).Trim(), reader.GetString(10), reader.GetInt32(11), reader.GetDecimal(12)));
        }
        return Results.Ok(orders.Values);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot load orders from SQL Server");
        return Results.Problem("Không tải được đơn hàng từ database.", statusCode: 503);
    }
});

app.MapPost("/api/orders", async (NewOrderRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (string.IsNullOrWhiteSpace(request.CustomerCode) || request.Items.Count == 0 || request.Items.Any(item => item.Quantity <= 0)) return Results.BadRequest(new { message = "Đơn hàng cần có sản phẩm và số lượng hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var customerCommand = new SqlCommand("SELECT CustomerId FROM dbo.Customers WHERE CustomerCode=@CustomerCode AND Status=N'Ho\u1ea1t \u0111\u1ed9ng';", connection, transaction);
        customerCommand.Parameters.AddWithValue("@CustomerCode", request.CustomerCode);
        var customerId = await customerCommand.ExecuteScalarAsync(cancellationToken);
        if (customerId is null) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Không tìm thấy khách hàng đang hoạt động." }); }

        var orderCode = "DH" + DateTime.UtcNow.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99).ToString();
        var insertOrder = new SqlCommand("INSERT dbo.Orders(OrderCode,CustomerId,Status,PaymentMethod,OrderDate) OUTPUT INSERTED.OrderId VALUES(@Code,@CustomerId,N'Ch\u1edd duy\u1ec7t',@PaymentMethod,SYSUTCDATETIME());", connection, transaction);
        insertOrder.Parameters.AddWithValue("@Code", orderCode);
        insertOrder.Parameters.AddWithValue("@CustomerId", customerId);
        insertOrder.Parameters.AddWithValue("@PaymentMethod", request.PaymentMethod is "TRANSFER" ? "Chuy\u1ec3n kho\u1ea3n" : "COD");
        var orderId = Convert.ToInt32(await insertOrder.ExecuteScalarAsync(cancellationToken));
        decimal amount = 0;
        foreach (var line in request.Items)
        {
            var productCommand = new SqlCommand("SELECT ProductId, SalePrice, StockQuantity FROM dbo.Products WITH (UPDLOCK, ROWLOCK) WHERE ProductCode=@Code AND IsActive=1;", connection, transaction);
            productCommand.Parameters.AddWithValue("@Code", line.ProductCode);
            await using var productReader = await productCommand.ExecuteReaderAsync(cancellationToken);
            if (!await productReader.ReadAsync(cancellationToken)) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = $"Không tìm thấy sản phẩm {line.ProductCode}." }); }
            var productId = productReader.GetInt32(0);
            var price = productReader.GetDecimal(1);
            var stock = productReader.GetInt32(2);
            await productReader.DisposeAsync();
            if (stock < line.Quantity) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = $"Sản phẩm {line.ProductCode} không đủ tồn kho." }); }
            var detail = new SqlCommand("INSERT dbo.OrderDetails(OrderId,ProductId,Quantity,UnitPrice) VALUES(@OrderId,@ProductId,@Quantity,@UnitPrice);", connection, transaction);
            detail.Parameters.AddWithValue("@OrderId", orderId);
            detail.Parameters.AddWithValue("@ProductId", productId);
            detail.Parameters.AddWithValue("@Quantity", line.Quantity);
            detail.Parameters.AddWithValue("@UnitPrice", price);
            await detail.ExecuteNonQueryAsync(cancellationToken);
            amount += price * line.Quantity;
        }
        var customerDetails = new SqlCommand("SELECT FullName, Email, Phone FROM dbo.Customers WHERE CustomerId=@CustomerId;", connection, transaction);
        customerDetails.Parameters.AddWithValue("@CustomerId", customerId);
        await using var customerReader = await customerDetails.ExecuteReaderAsync(cancellationToken);
        if (!await customerReader.ReadAsync(cancellationToken)) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Customer details could not be read." }); }
        var customerName = customerReader.GetString(0);
        var customerEmail = customerReader.GetString(1);
        var customerPhone = customerReader.GetString(2);
        await customerReader.DisposeAsync();
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { code = orderCode, amount, customer = new { name = customerName, email = customerEmail, phone = customerPhone } });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot create order in SQL Server");
        return Results.Problem("Không ghi được đơn hàng vào database.", statusCode: 503);
    }
});

app.MapPut("/api/orders/{code}/status", async (string code, UpdateOrderStatusRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (request.Status is not ("\u0110ang giao" or "Ho\u00e0n th\u00e0nh" or "\u0110\u00e3 h\u1ee7y" or "Giao th\u1ea5t b\u1ea1i")) return Results.BadRequest(new { message = "Trạng thái đơn hàng không hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var orderCommand = new SqlCommand("SELECT OrderId, Status FROM dbo.Orders WITH (UPDLOCK, ROWLOCK) WHERE OrderCode=@Code;", connection, transaction);
        orderCommand.Parameters.AddWithValue("@Code", code);
        int orderId;
        string currentStatus;
        await using (var reader = await orderCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)) { await transaction.RollbackAsync(cancellationToken); return Results.NotFound(); }
            orderId = reader.GetInt32(0);
            currentStatus = reader.GetString(1);
        }
        var stockChanges = new List<object>();
        if (request.Status == "\u0110ang giao")
        {
            if (currentStatus != "Ch\u1edd duy\u1ec7t") { await transaction.RollbackAsync(cancellationToken); return Results.Conflict(new { message = "Chỉ đơn đang chờ duyệt mới được xuất giao." }); }
            var detailsCommand = new SqlCommand("SELECT od.OrderDetailId,p.ProductId,p.ProductCode,od.Quantity FROM dbo.OrderDetails od JOIN dbo.Products p ON p.ProductId=od.ProductId WHERE od.OrderId=@OrderId;", connection, transaction);
            detailsCommand.Parameters.AddWithValue("@OrderId", orderId);
            var details = new List<(int DetailId,int ProductId,string Code,int Quantity)>();
            await using (var reader = await detailsCommand.ExecuteReaderAsync(cancellationToken))
                while (await reader.ReadAsync(cancellationToken)) details.Add((reader.GetInt32(0),reader.GetInt32(1),reader.GetString(2).Trim(),reader.GetInt32(3)));
            if (details.Count == 0) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Đơn hàng chưa có sản phẩm." }); }
            foreach (var detail in details)
            {
                var updateStock = new SqlCommand("UPDATE dbo.Products WITH (UPDLOCK, ROWLOCK) SET StockQuantity=StockQuantity-@Quantity, UpdatedAt=SYSUTCDATETIME() WHERE ProductId=@ProductId AND StockQuantity>=@Quantity; SELECT @@ROWCOUNT;", connection, transaction);
                updateStock.Parameters.AddWithValue("@Quantity",detail.Quantity);
                updateStock.Parameters.AddWithValue("@ProductId",detail.ProductId);
                if (Convert.ToInt32(await updateStock.ExecuteScalarAsync(cancellationToken)) == 0) { await transaction.RollbackAsync(cancellationToken); return Results.Conflict(new { message = $"Tồn kho của {detail.Code} không đủ." }); }
                var movement = new SqlCommand("INSERT dbo.InventoryMovements(ProductId,OrderDetailId,MovementType,QuantityChange) VALUES(@ProductId,@DetailId,'XUAT',-@Quantity); SELECT StockQuantity FROM dbo.Products WHERE ProductId=@ProductId;", connection, transaction);
                movement.Parameters.AddWithValue("@ProductId",detail.ProductId);
                movement.Parameters.AddWithValue("@DetailId",detail.DetailId);
                movement.Parameters.AddWithValue("@Quantity",detail.Quantity);
                var stock = Convert.ToInt32(await movement.ExecuteScalarAsync(cancellationToken));
                stockChanges.Add(new { id = detail.Code, stock });
            }
        }
        var updateOrder = new SqlCommand("UPDATE dbo.Orders SET Status=@Status WHERE OrderId=@OrderId;", connection, transaction);
        updateOrder.Parameters.AddWithValue("@Status",request.Status);
        updateOrder.Parameters.AddWithValue("@OrderId",orderId);
        await updateOrder.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { code, status = request.Status, stockChanges });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot update order status");
        return Results.Problem("Không cập nhật được đơn hàng trong database.", statusCode: 503);
    }
});

app.MapGet("/api/receipts", async (IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    const string sql = """
        SELECT r.ReceiptCode, s.SupplierName, r.ReceivedAt, p.ProductCode, p.ProductName, d.Quantity, d.UnitCost
        FROM dbo.Receipts r
        INNER JOIN dbo.Suppliers s ON s.SupplierId = r.SupplierId
        LEFT JOIN dbo.ReceiptDetails d ON d.ReceiptId = r.ReceiptId
        LEFT JOIN dbo.Products p ON p.ProductId = d.ProductId
        WHERE r.Status = N'Hoàn thành'
        ORDER BY r.ReceivedAt DESC, r.ReceiptCode;
        """;
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var receipts = new Dictionary<string, ReceiptDto>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync(cancellationToken))
        {
            var code = reader.GetString(0).Trim();
            if (!receipts.TryGetValue(code, out var receipt))
            {
                receipt = new ReceiptDto(code, reader.GetString(1), reader.GetDateTime(2).ToString("dd/MM/yyyy"), []);
                receipts.Add(code, receipt);
            }
            if (!reader.IsDBNull(3))
            {
                var quantity = reader.GetInt32(5);
                var unitCost = reader.GetDecimal(6);
                receipt.Items.Add(new(reader.GetString(3).Trim(), reader.GetString(4), quantity, unitCost, quantity * unitCost));
            }
        }
        return Results.Ok(receipts.Values);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot load receipts from SQL Server");
        return Results.Problem("Không tải được phiếu nhập từ database.", statusCode: 503);
    }
});

app.MapPost("/api/receipts", async (NewReceiptRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (request.Items.Count == 0 || request.Items.Any(item => item.Quantity <= 0 || item.UnitCost < 0)) return Results.BadRequest(new { message = "Phiếu nhập cần có dòng hàng hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var supplierCommand = new SqlCommand("SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName=@Name AND IsActive=1;", connection, transaction);
        supplierCommand.Parameters.AddWithValue("@Name", request.SupplierName);
        var supplierId = await supplierCommand.ExecuteScalarAsync(cancellationToken);
        if (supplierId is null) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Không tìm thấy nhà cung cấp đang hoạt động." }); }
        var receiptCode = "PN" + DateTime.UtcNow.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99).ToString();
        var receiptCommand = new SqlCommand("INSERT dbo.Receipts(ReceiptCode,SupplierId,Status,ReceivedAt) OUTPUT INSERTED.ReceiptId VALUES(@Code,@SupplierId,N'Hoàn thành',SYSUTCDATETIME());", connection, transaction);
        receiptCommand.Parameters.AddWithValue("@Code", receiptCode);
        receiptCommand.Parameters.AddWithValue("@SupplierId", supplierId);
        var receiptId = Convert.ToInt32(await receiptCommand.ExecuteScalarAsync(cancellationToken));
        foreach (var line in request.Items)
        {
            var productCommand = new SqlCommand("SELECT ProductId FROM dbo.Products WITH (UPDLOCK, ROWLOCK) WHERE ProductCode=@Code AND IsActive=1;", connection, transaction);
            productCommand.Parameters.AddWithValue("@Code", line.ProductCode);
            var productId = await productCommand.ExecuteScalarAsync(cancellationToken);
            if (productId is null) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = $"Không tìm thấy sản phẩm {line.ProductCode}." }); }
            var detailCommand = new SqlCommand("INSERT dbo.ReceiptDetails(ReceiptId,ProductId,Quantity,UnitCost) OUTPUT INSERTED.ReceiptDetailId VALUES(@ReceiptId,@ProductId,@Quantity,@UnitCost);", connection, transaction);
            detailCommand.Parameters.AddWithValue("@ReceiptId", receiptId);
            detailCommand.Parameters.AddWithValue("@ProductId", productId);
            detailCommand.Parameters.AddWithValue("@Quantity", line.Quantity);
            detailCommand.Parameters.AddWithValue("@UnitCost", line.UnitCost);
            var detailId = Convert.ToInt32(await detailCommand.ExecuteScalarAsync(cancellationToken));
            var stockCommand = new SqlCommand("UPDATE dbo.Products SET StockQuantity=StockQuantity+@Quantity, CostPrice=@UnitCost, UpdatedAt=SYSUTCDATETIME() WHERE ProductId=@ProductId; INSERT dbo.InventoryMovements(ProductId,ReceiptDetailId,MovementType,QuantityChange) VALUES(@ProductId,@DetailId,'NHAP',@Quantity);", connection, transaction);
            stockCommand.Parameters.AddWithValue("@Quantity", line.Quantity);
            stockCommand.Parameters.AddWithValue("@UnitCost", line.UnitCost);
            stockCommand.Parameters.AddWithValue("@ProductId", productId);
            stockCommand.Parameters.AddWithValue("@DetailId", detailId);
            await stockCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { code = receiptCode });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot create receipt in SQL Server");
        return Results.Problem("Không ghi được phiếu nhập vào database.", statusCode: 503);
    }
});

app.MapPost("/api/stock-adjustments", async (StockAdjustmentRequest request, IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = GetConnectionString(config);
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);
    if (request.CountedStock < 0 || string.IsNullOrWhiteSpace(request.Reason)) return Results.BadRequest(new { message = "Số kiểm kê và lý do chưa hợp lệ." });
    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var productCommand = new SqlCommand("SELECT ProductId, StockQuantity FROM dbo.Products WITH (UPDLOCK, ROWLOCK) WHERE ProductCode=@Code AND IsActive=1;", connection, transaction);
        productCommand.Parameters.AddWithValue("@Code", request.ProductCode);
        int productId;
        int currentStock;
        await using (var reader = await productCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)) { await transaction.RollbackAsync(cancellationToken); return Results.NotFound(); }
            productId = reader.GetInt32(0);
            currentStock = reader.GetInt32(1);
        }
        if (currentStock != request.ExpectedStock) { await transaction.RollbackAsync(cancellationToken); return Results.Conflict(new { message = "Tồn kho đã đổi trong lúc kiểm kê. Hãy tải lại và kiểm kê lại." }); }
        var delta = request.CountedStock - currentStock;
        if (delta == 0) { await transaction.RollbackAsync(cancellationToken); return Results.BadRequest(new { message = "Số kiểm kê khớp tồn kho, không cần điều chỉnh." }); }
        var adjustmentCommand = new SqlCommand("INSERT dbo.StockAdjustments(ProductId,StockBefore,CountedQuantity,QuantityChange,Reason) OUTPUT INSERTED.StockAdjustmentId VALUES(@ProductId,@Before,@Counted,@Delta,@Reason);", connection, transaction);
        adjustmentCommand.Parameters.AddWithValue("@ProductId", productId);
        adjustmentCommand.Parameters.AddWithValue("@Before", currentStock);
        adjustmentCommand.Parameters.AddWithValue("@Counted", request.CountedStock);
        adjustmentCommand.Parameters.AddWithValue("@Delta", delta);
        adjustmentCommand.Parameters.AddWithValue("@Reason", request.Reason.Trim());
        var adjustmentId = Convert.ToInt32(await adjustmentCommand.ExecuteScalarAsync(cancellationToken));
        var updateCommand = new SqlCommand("UPDATE dbo.Products SET StockQuantity=@Counted, UpdatedAt=SYSUTCDATETIME() WHERE ProductId=@ProductId; INSERT dbo.InventoryMovements(ProductId,StockAdjustmentId,MovementType,QuantityChange) VALUES(@ProductId,@AdjustmentId,'DIEU_CHINH',@Delta);", connection, transaction);
        updateCommand.Parameters.AddWithValue("@Counted", request.CountedStock);
        updateCommand.Parameters.AddWithValue("@ProductId", productId);
        updateCommand.Parameters.AddWithValue("@AdjustmentId", adjustmentId);
        updateCommand.Parameters.AddWithValue("@Delta", delta);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { productCode = request.ProductCode, stock = request.CountedStock, delta });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Cannot save stock adjustment");
        return Results.Problem("Không lưu được điều chỉnh kho vào database.", statusCode: 503);
    }
});

app.MapGet("/api/database", async (IConfiguration config, CancellationToken cancellationToken) =>
{
    var connectionString = Environment.GetEnvironmentVariable("SMARTSHOP_CONNECTION_STRING")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__SmartShop")
        ?? config.GetConnectionString("SmartShop");

    if (string.IsNullOrWhiteSpace(connectionString))
        return Results.Problem("Chưa cấu hình chuỗi kết nối SQL Server.", statusCode: 503);

    try
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(cancellationToken);
        return Results.Ok(new { status = "connected", database = connection.Database });
    }
    catch (Exception exception) when (exception is SqlException or InvalidOperationException)
    {
        app.Logger.LogError(exception, "Cannot connect to SQL Server");
        return Results.Problem("Không kết nối được SQL Server. Kiểm tra cấu hình và trạng thái máy chủ.", statusCode: 503);
    }
});

app.Run();

static string? GetConnectionString(IConfiguration config) =>
    Environment.GetEnvironmentVariable("SMARTSHOP_CONNECTION_STRING")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__SmartShop")
    ?? config.GetConnectionString("SmartShop");

static bool IsValidProduct(SaveProductRequest request) =>
    !string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 160
    && !string.IsNullOrWhiteSpace(request.Category) && request.Category.Length <= 100
    && request.Cost > 0 && request.MarkupPercent is >= 0 and <= 1000
    && CalculateSalePrice(request) > 0;

static decimal CalculateSalePrice(SaveProductRequest request) =>
    decimal.Round(request.Cost * (1 + request.MarkupPercent / 100), 2, MidpointRounding.AwayFromZero);

static void AddProductParameters(SqlCommand command, SaveProductRequest request)
{
    command.Parameters.Add("@Category", System.Data.SqlDbType.NVarChar, 100).Value = request.Category.Trim();
    command.Parameters.Add("@Name", System.Data.SqlDbType.NVarChar, 160).Value = request.Name.Trim();
    command.Parameters.Add("@Description", System.Data.SqlDbType.NVarChar, 1000).Value = (object?)request.Description ?? DBNull.Value;
    command.Parameters.Add(new SqlParameter("@Price", System.Data.SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = CalculateSalePrice(request) });
    command.Parameters.Add(new SqlParameter("@Cost", System.Data.SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = request.Cost });
    command.Parameters.Add("@Image", System.Data.SqlDbType.NVarChar, 500).Value = (object?)request.ImageUrl ?? DBNull.Value;
}

sealed record OrderDto(string Code, string Customer, string Email, string Phone, string Status, string Pay, string Date, decimal Amount, string Address, List<OrderItemDto> Items);
sealed record OrderItemDto(string ProductId, string Name, int Quantity, decimal UnitPrice);
sealed record ReceiptDto(string Code, string Supplier, string Date, List<ReceiptLineDto> Items);
sealed record ReceiptLineDto(string ProductId, string ProductName, int Quantity, decimal UnitCost, decimal Total);
sealed record NewOrderRequest(string? CustomerCode, string? PaymentMethod, List<NewOrderItem> Items);
sealed record NewOrderItem(string ProductCode, int Quantity);
sealed record NewReceiptRequest(string SupplierName, List<NewReceiptLine> Items);
sealed record NewReceiptLine(string ProductCode, int Quantity, decimal UnitCost);
sealed record ChangeCustomerStatusRequest(string Status);
sealed record SaveProductRequest(string Name, string? Description, decimal Price, decimal Cost, decimal MarkupPercent, string Category, string? ImageUrl);
sealed record RegisterRequest(string Name, string Email, string Phone, string Password);
sealed record LoginRequest(string Email, string Password);
sealed record SaveAddressRequest(string CustomerCode, string Recipient, string Phone, string Line, string? Ward, string District, string City, bool IsDefault);
sealed record StockAdjustmentRequest(string ProductCode, int ExpectedStock, int CountedStock, string Reason);
sealed record UpdateOrderStatusRequest(string Status);
