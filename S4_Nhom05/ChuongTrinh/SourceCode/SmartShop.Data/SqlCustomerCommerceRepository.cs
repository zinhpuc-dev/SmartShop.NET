using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

// Mục đích: Giao dịch SQL cho hồ sơ, địa chỉ, giỏ hàng, voucher và đơn khách hàng.
namespace SmartShop.Data;

public sealed class SqlCustomerCommerceRepository(string connectionString) : ICustomerCommerceRepository
{
    public void EnsureSchema()
    {
        const string sql = """
            IF COL_LENGTH(N'dbo.Customers', N'ProfileVersion') IS NULL
                ALTER TABLE dbo.Customers ADD ProfileVersion ROWVERSION NOT NULL;
            IF COL_LENGTH(N'dbo.Addresses', N'IsActive') IS NULL
                ALTER TABLE dbo.Addresses ADD IsActive BIT NOT NULL CONSTRAINT DF_Addresses_IsActive DEFAULT 1 WITH VALUES;
            IF COL_LENGTH(N'dbo.Orders', N'StockReservedAt') IS NULL
                ALTER TABLE dbo.Orders ADD StockReservedAt DATETIME2(0) NULL;
            IF COL_LENGTH(N'dbo.Orders', N'CancellationRequestedAt') IS NULL
                ALTER TABLE dbo.Orders ADD CancellationRequestedAt DATETIME2(0) NULL;
            IF COL_LENGTH(N'dbo.Orders', N'RefundReference') IS NULL
                ALTER TABLE dbo.Orders ADD RefundReference VARCHAR(80) NULL;
            IF COL_LENGTH(N'dbo.Orders', N'VoucherId') IS NULL ALTER TABLE dbo.Orders ADD VoucherId INT NULL;
            IF COL_LENGTH(N'dbo.Orders', N'VoucherCode') IS NULL ALTER TABLE dbo.Orders ADD VoucherCode NVARCHAR(50) NULL;
            IF COL_LENGTH(N'dbo.Orders', N'DiscountAmount') IS NULL
                ALTER TABLE dbo.Orders ADD DiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT 0 WITH VALUES;
            IF OBJECT_ID(N'dbo.Vouchers',N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Vouchers(
                    VoucherId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Vouchers PRIMARY KEY,
                    VoucherCode NVARCHAR(50) NOT NULL CONSTRAINT UQ_Vouchers_VoucherCode UNIQUE,
                    DiscountAmount DECIMAL(18,2) NOT NULL,
                    MinimumOrderAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Vouchers_MinimumOrderAmount DEFAULT 0,
                    MaximumRedemptions INT NULL,
                    RedeemedCount INT NOT NULL CONSTRAINT DF_Vouchers_RedeemedCount DEFAULT 0,
                    UsesPerCustomer INT NOT NULL CONSTRAINT DF_Vouchers_UsesPerCustomer DEFAULT 1,
                    StartsAt DATETIME2(0) NOT NULL,
                    EndsAt DATETIME2(0) NOT NULL,
                    IsActive BIT NOT NULL CONSTRAINT DF_Vouchers_IsActive DEFAULT 1,
                    CONSTRAINT CK_Vouchers_Amounts CHECK (DiscountAmount>0 AND MinimumOrderAmount>=0),
                    CONSTRAINT CK_Vouchers_Usage CHECK (RedeemedCount>=0 AND UsesPerCustomer>0 AND (MaximumRedemptions IS NULL OR MaximumRedemptions>0)),
                    CONSTRAINT CK_Vouchers_Dates CHECK (EndsAt>StartsAt)
                );
            END;
            IF OBJECT_ID(N'dbo.VoucherRedemptions',N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.VoucherRedemptions(
                    VoucherRedemptionId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_VoucherRedemptions PRIMARY KEY,
                    VoucherId INT NOT NULL,
                    CustomerId INT NOT NULL,
                    OrderId INT NOT NULL,
                    DiscountAmount DECIMAL(18,2) NOT NULL,
                    RequestKey UNIQUEIDENTIFIER NOT NULL,
                    RedeemedAt DATETIME2(0) NOT NULL CONSTRAINT DF_VoucherRedemptions_RedeemedAt DEFAULT SYSUTCDATETIME(),
                    CONSTRAINT UQ_VoucherRedemptions_RequestKey UNIQUE(RequestKey),
                    CONSTRAINT UQ_VoucherRedemptions_Order UNIQUE(OrderId),
                    CONSTRAINT FK_VoucherRedemptions_Vouchers FOREIGN KEY(VoucherId) REFERENCES dbo.Vouchers(VoucherId),
                    CONSTRAINT FK_VoucherRedemptions_Customers FOREIGN KEY(CustomerId) REFERENCES dbo.Customers(CustomerId),
                    CONSTRAINT FK_VoucherRedemptions_Orders FOREIGN KEY(OrderId) REFERENCES dbo.Orders(OrderId)
                );
            END;
            IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_Orders_Vouchers')
                ALTER TABLE dbo.Orders ADD CONSTRAINT FK_Orders_Vouchers FOREIGN KEY(VoucherId) REFERENCES dbo.Vouchers(VoucherId);
            IF NOT EXISTS(SELECT 1 FROM dbo.Vouchers WHERE VoucherCode=N'SMARTSHOP100')
                INSERT dbo.Vouchers(VoucherCode,DiscountAmount,MinimumOrderAmount,MaximumRedemptions,UsesPerCustomer,StartsAt,EndsAt)
                VALUES(N'SMARTSHOP100',100000,500000,1000,1,'20260101','20271231');
            IF OBJECT_ID(N'dbo.CheckoutRequests', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CheckoutRequests(
                    CheckoutRequestId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CheckoutRequests PRIMARY KEY,
                    UserAccountId INT NOT NULL,
                    RequestKey UNIQUEIDENTIFIER NOT NULL,
                    OrderId INT NOT NULL,
                    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_CheckoutRequests_CreatedAt DEFAULT SYSUTCDATETIME(),
                    CONSTRAINT UQ_CheckoutRequests_User_Request UNIQUE(UserAccountId, RequestKey),
                    CONSTRAINT FK_CheckoutRequests_UserAccounts FOREIGN KEY(UserAccountId) REFERENCES dbo.UserAccounts(UserAccountId),
                    CONSTRAINT FK_CheckoutRequests_Orders FOREIGN KEY(OrderId) REFERENCES dbo.Orders(OrderId)
                );
            END;
            IF OBJECT_ID(N'dbo.CustomerCartItems', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CustomerCartItems (
                    CustomerCartItemId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerCartItems PRIMARY KEY,
                    CustomerId INT NOT NULL,
                    ProductId INT NOT NULL,
                    Quantity INT NOT NULL,
                    UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_CustomerCartItems_UpdatedAt DEFAULT SYSUTCDATETIME(),
                    CONSTRAINT FK_CustomerCartItems_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId),
                    CONSTRAINT FK_CustomerCartItems_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(ProductId),
                    CONSTRAINT CK_CustomerCartItems_Quantity CHECK (Quantity BETWEEN 1 AND 99),
                    CONSTRAINT UQ_CustomerCartItems_Customer_Product UNIQUE (CustomerId, ProductId)
                );
            END;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();
        command.ExecuteNonQuery();
    }

    // Giải thích: Đọc hồ sơ khách hàng kèm rowversion.
    public CustomerProfile? GetProfile(int userAccountId)
    {
        const string sql = """
            SELECT c.FullName, c.Phone, c.ProfileVersion
            FROM dbo.UserAccounts ua
            INNER JOIN dbo.Customers c ON c.CustomerId = ua.CustomerId
            WHERE ua.UserAccountId = @AccountId AND ua.IsActive = 1 AND c.Status = N'Hoạt động';
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        connection.Open();
        using var reader = command.ExecuteReader();
        return reader.Read() ? new CustomerProfile(reader.GetString(0), reader.GetString(1), (byte[])reader[2]) : null;
    }

    // Giải thích: Cập nhật hồ sơ nếu rowversion vẫn còn khớp.
    public bool UpdateProfile(int userAccountId, string fullName, string phone, byte[] expectedVersion)
    {
        const string sql = """
            UPDATE c SET FullName=@FullName, Phone=@Phone
            FROM dbo.Customers c
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=c.CustomerId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND c.Status=N'Hoạt động' AND c.ProfileVersion=@Version;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 120).Value = fullName.Trim();
        command.Parameters.Add("@Phone", SqlDbType.VarChar, 20).Value = phone.Trim();
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        command.Parameters.Add("@Version", SqlDbType.Timestamp).Value = expectedVersion;
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    // Giải thích: Đọc địa chỉ còn hoạt động của khách hàng.
    public IReadOnlyList<CustomerAddress> GetAddresses(int userAccountId)
    {
        const string sql = """
            SELECT a.AddressId,a.RecipientName,a.Phone,a.AddressLine,a.Ward,a.District,a.City,a.IsDefault
            FROM dbo.Addresses a
            INNER JOIN dbo.Customers c ON c.CustomerId=a.CustomerId
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=c.CustomerId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND c.Status=N'Hoạt động' AND a.IsActive=1
            ORDER BY a.IsDefault DESC,a.AddressId DESC;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        connection.Open();
        using var reader = command.ExecuteReader();
        var addresses = new List<CustomerAddress>();
        while (reader.Read())
            addresses.Add(new CustomerAddress(reader.GetInt32(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),reader.GetString(5),reader.GetString(6),reader.GetBoolean(7)));
        return addresses;
    }

    // Giải thích: Tạo hoặc cập nhật địa chỉ trong phạm vi tài khoản sở hữu.
    public bool SaveAddress(int userAccountId, CustomerAddress address)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var customerId = GetActiveCustomerId(connection, transaction, userAccountId);
            if (customerId is null) return RollbackWithBool(transaction, false);
            if (address.IsDefault)
            {
                using var clearDefault = new SqlCommand("UPDATE dbo.Addresses SET IsDefault=0 WHERE CustomerId=@CustomerId;", connection, transaction);
                clearDefault.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                clearDefault.ExecuteNonQuery();
            }

            int changed;
            using (var command = new SqlCommand(address.AddressId > 0 ? """
                UPDATE dbo.Addresses SET RecipientName=@Name,Phone=@Phone,AddressLine=@Line,Ward=@Ward,District=@District,City=@City,IsDefault=@Default
                WHERE AddressId=@AddressId AND CustomerId=@CustomerId AND IsActive=1;
                SELECT @@ROWCOUNT;
                """ : """
                INSERT dbo.Addresses(CustomerId,RecipientName,Phone,AddressLine,Ward,District,City,IsDefault)
                VALUES(@CustomerId,@Name,@Phone,@Line,@Ward,@District,@City,@Default);
                SELECT 1;
                """, connection, transaction))
            {
                command.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                command.Parameters.Add("@AddressId", SqlDbType.Int).Value = address.AddressId;
                command.Parameters.Add("@Name", SqlDbType.NVarChar, 120).Value = address.RecipientName.Trim();
                command.Parameters.Add("@Phone", SqlDbType.VarChar, 20).Value = address.Phone.Trim();
                command.Parameters.Add("@Line", SqlDbType.NVarChar, 250).Value = address.AddressLine.Trim();
                command.Parameters.Add("@Ward", SqlDbType.NVarChar, 100).Value = (object?)address.Ward?.Trim() ?? DBNull.Value;
                command.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value = address.District.Trim();
                command.Parameters.Add("@City", SqlDbType.NVarChar, 100).Value = address.City.Trim();
                command.Parameters.Add("@Default", SqlDbType.Bit).Value = address.IsDefault;
                changed = Convert.ToInt32(command.ExecuteScalar());
            }
            if (changed == 1) transaction.Commit(); else transaction.Rollback();
            return changed == 1;
        }
        catch { transaction.Rollback(); throw; }
    }

    // Giải thích: Xóa mềm địa chỉ thuộc quyền sở hữu của khách hàng.
    public bool DeleteAddress(int userAccountId, int addressId)
    {
        const string sql = """
            UPDATE a SET IsActive=0, IsDefault=0
            FROM dbo.Addresses a
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=a.CustomerId
            INNER JOIN dbo.Customers c ON c.CustomerId=a.CustomerId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND c.Status=N'Hoạt động' AND a.AddressId=@AddressId AND a.IsActive=1;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        command.Parameters.Add("@AddressId", SqlDbType.Int).Value = addressId;
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    // Giải thích: Đọc dòng giỏ, trạng thái sản phẩm và tồn khả dụng.
    public IReadOnlyList<ShoppingCartLine> GetCart(int userAccountId)
    {
        const string sql = """
            SELECT p.ProductCode, p.ProductName, c.CategoryName,
                   COALESCE(NULLIF(p.ImageUrl, N''), CASE c.CategoryName
                     WHEN N'Âm thanh' THEN N'https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=900&q=85'
                     WHEN N'Phụ kiện' THEN N'https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=900&q=85'
                     ELSE N'https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=900&q=85' END),
                   p.SalePrice, ci.Quantity, CASE WHEN p.StockQuantity - COALESCE(reserved.Quantity, 0) < 0 THEN 0 ELSE p.StockQuantity - COALESCE(reserved.Quantity, 0) END, p.IsActive, c.IsActive
            FROM dbo.CustomerCartItems ci
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId = ci.CustomerId
            INNER JOIN dbo.Customers customer ON customer.CustomerId = ci.CustomerId
            INNER JOIN dbo.Products p ON p.ProductId = ci.ProductId
            INNER JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
            OUTER APPLY (
                SELECT SUM(d.Quantity) AS Quantity
                FROM dbo.Orders o
                INNER JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
                WHERE d.ProductId=p.ProductId AND o.Status IN (N'Chờ duyệt', N'Đã duyệt') AND o.StockReservedAt IS NULL
            ) reserved
            WHERE ua.UserAccountId = @AccountId AND ua.IsActive = 1 AND customer.Status = N'Hoạt động'
            ORDER BY ci.UpdatedAt DESC, ci.CustomerCartItemId DESC;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        connection.Open();
        using var reader = command.ExecuteReader();
        var lines = new List<ShoppingCartLine>();
        while (reader.Read())
            lines.Add(new ShoppingCartLine(reader.GetString(0).Trim(), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetDecimal(4), reader.GetInt32(5), reader.GetInt32(6),
                reader.GetInt32(6) >= reader.GetInt32(5) && reader.GetBoolean(7) && reader.GetBoolean(8)));
        return lines;
    }

    // Giải thích: Thêm sản phẩm vào giỏ và báo lỗi nếu không đủ tồn.
    public string? AddToCart(int userAccountId, string productCode, int quantity)
    {
        if (quantity is < 1 or > 99) return "Số lượng phải từ 1 đến 99.";
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var customerId = GetActiveCustomerId(connection, transaction, userAccountId);
            if (customerId is null) return RollbackWith(transaction, "Không tìm thấy tài khoản khách hàng đang hoạt động.");

            using var product = new SqlCommand("""
                SELECT p.ProductId, p.StockQuantity - COALESCE((
                    SELECT SUM(d.Quantity) FROM dbo.OrderDetails d
                    INNER JOIN dbo.Orders o ON o.OrderId=d.OrderId
                    WHERE d.ProductId=p.ProductId AND o.Status IN (N'Chờ duyệt', N'Đã duyệt') AND o.StockReservedAt IS NULL
                ), 0) AS AvailableQuantity
                FROM dbo.Products p WITH (UPDLOCK, HOLDLOCK)
                WHERE p.ProductCode = @Code AND p.IsActive = 1;
                """, connection, transaction);
            product.Parameters.Add("@Code", SqlDbType.VarChar, 8).Value = productCode;
            using var reader = product.ExecuteReader();
            if (!reader.Read())
            {
                reader.Close();
                return RollbackWith(transaction, "Sản phẩm không còn được bán.");
            }
            var productId = reader.GetInt32(0);
            var stock = reader.GetInt32(1);
            reader.Close();

            using var upsert = new SqlCommand("""
                DECLARE @current INT = (SELECT Quantity FROM dbo.CustomerCartItems WITH (UPDLOCK, HOLDLOCK)
                    WHERE CustomerId=@CustomerId AND ProductId=@ProductId);
                IF COALESCE(@current, 0) + @Quantity > @Stock
                    THROW 51031, 'Cart quantity exceeds available stock.', 1;
                IF @current IS NULL
                    INSERT dbo.CustomerCartItems(CustomerId, ProductId, Quantity) VALUES(@CustomerId, @ProductId, @Quantity);
                ELSE
                    UPDATE dbo.CustomerCartItems SET Quantity=@current + @Quantity, UpdatedAt=SYSUTCDATETIME()
                    WHERE CustomerId=@CustomerId AND ProductId=@ProductId;
                """, connection, transaction);
            upsert.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
            upsert.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;
            upsert.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
            upsert.Parameters.Add("@Stock", SqlDbType.Int).Value = stock;
            upsert.ExecuteNonQuery();
            transaction.Commit();
            return null;
        }
        catch (SqlException ex) when (ex.Number == 51031)
        {
            transaction.Rollback();
            return "Số lượng trong giỏ vượt quá hàng hiện có.";
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // Giải thích: Đổi số lượng giỏ; yêu cầu AJAX trả JSON để tránh tải lại trang.
    public string? UpdateCartQuantity(int userAccountId, string productCode, int quantity)
    {
        if (quantity is < 1 or > 99) return "Số lượng phải từ 1 đến 99.";
        const string sql = """
            UPDATE ci SET Quantity=@Quantity, UpdatedAt=SYSUTCDATETIME()
            FROM dbo.CustomerCartItems ci
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=ci.CustomerId
            INNER JOIN dbo.Products p ON p.ProductId=ci.ProductId AND p.IsActive=1
            INNER JOIN dbo.Customers c ON c.CustomerId=ci.CustomerId AND c.Status=N'Hoạt động'
            OUTER APPLY (
                SELECT SUM(d.Quantity) AS Quantity FROM dbo.OrderDetails d
                INNER JOIN dbo.Orders o ON o.OrderId=d.OrderId
                WHERE d.ProductId=p.ProductId AND o.Status IN (N'Chờ duyệt', N'Đã duyệt') AND o.StockReservedAt IS NULL
            ) reserved
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND p.ProductCode=@Code AND p.StockQuantity-COALESCE(reserved.Quantity,0) >= @Quantity;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        command.Parameters.Add("@Code", SqlDbType.VarChar, 8).Value = productCode;
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar()) == 1 ? null : "Không thể cập nhật số lượng; vui lòng kiểm tra hàng tồn.";
    }

    // Giải thích: Kiểm tra hạn dùng, hạn mức và điều kiện voucher.
    public VoucherQuote PreviewVoucher(int userAccountId, string code)
    {
        code = code.Trim();
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        decimal subtotal;
        using (var total = new SqlCommand("""
            SELECT COALESCE(SUM(CONVERT(DECIMAL(18,2),ci.Quantity)*p.SalePrice),0)
            FROM dbo.UserAccounts ua
            INNER JOIN dbo.Customers c ON c.CustomerId=ua.CustomerId AND c.Status=N'Hoạt động'
            LEFT JOIN dbo.CustomerCartItems ci ON ci.CustomerId=c.CustomerId
            LEFT JOIN dbo.Products p ON p.ProductId=ci.ProductId AND p.IsActive=1
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1;
            """, connection))
        {
            total.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
            subtotal = Convert.ToDecimal(total.ExecuteScalar());
        }
        if (string.IsNullOrWhiteSpace(code)) return new VoucherQuote(false, "Hãy nhập mã voucher.", null, 0, subtotal);
        using var command = new SqlCommand("""
            SELECT v.VoucherId,v.DiscountAmount,v.MinimumOrderAmount,v.MaximumRedemptions,v.RedeemedCount,v.UsesPerCustomer,
                   v.StartsAt,v.EndsAt,v.IsActive,
                   (SELECT COUNT(*) FROM dbo.VoucherRedemptions vr WHERE vr.VoucherId=v.VoucherId AND vr.CustomerId=c.CustomerId)
            FROM dbo.Vouchers v
            INNER JOIN dbo.UserAccounts ua ON ua.UserAccountId=@AccountId AND ua.IsActive=1
            INNER JOIN dbo.Customers c ON c.CustomerId=ua.CustomerId AND c.Status=N'Hoạt động'
            WHERE v.VoucherCode=@Code;
            """, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        command.Parameters.Add("@Code", SqlDbType.NVarChar, 50).Value = code;
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return new VoucherQuote(false, "Mã voucher không tồn tại.", code, 0, subtotal);
        var discount = reader.GetDecimal(1);
        var minimum = reader.GetDecimal(2);
        var maxCount = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
        var redeemedCount = reader.GetInt32(4);
        var usesPerCustomer = reader.GetInt32(5);
        var startsAt = reader.GetDateTime(6);
        var endsAt = reader.GetDateTime(7);
        var active = reader.GetBoolean(8);
        var customerUses = reader.GetInt32(9);
        var now = DateTime.UtcNow;
        var error = !active ? "Mã voucher hiện không hoạt động."
            : now < startsAt ? "Mã voucher chưa có hiệu lực."
            : now >= endsAt ? "Mã voucher đã hết hạn."
            : maxCount is int cap && redeemedCount >= cap ? "Mã voucher đã hết lượt sử dụng."
            : customerUses >= usesPerCustomer ? "Bạn đã sử dụng hết lượt của mã voucher này."
            : subtotal < minimum ? $"Đơn hàng cần đạt {minimum:N0} ₫ để dùng mã này."
            : null;
        reader.Close();
        return error is null
            ? new VoucherQuote(true, "Áp dụng voucher thành công.", code, Math.Min(discount, subtotal), subtotal)
            : new VoucherQuote(false, error, code, 0, subtotal);
    }

    // Giải thích: Xóa sản phẩm khỏi giỏ của tài khoản hiện tại.
    public bool RemoveFromCart(int userAccountId, string productCode)
    {
        const string sql = """
            DELETE ci FROM dbo.CustomerCartItems ci
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=ci.CustomerId
            INNER JOIN dbo.Customers c ON c.CustomerId=ci.CustomerId AND c.Status=N'Hoạt động'
            INNER JOIN dbo.Products p ON p.ProductId=ci.ProductId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND p.ProductCode=@Code;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        command.Parameters.Add("@Code", SqlDbType.VarChar, 8).Value = productCode;
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    // Giải thích: Tạo đơn trong giao dịch tuần tự, chống gửi lặp và ghi nhận voucher.
    public CheckoutResult PlaceOrder(int userAccountId, CheckoutRequest request)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var customerId = GetActiveCustomerId(connection, transaction, userAccountId);
            if (customerId is null) return RollbackWithResult(transaction, "Không tìm thấy tài khoản khách hàng đang hoạt động.");
            if (request.RequestKey == Guid.Empty)
                return RollbackWithResult(transaction, "Yêu cầu đặt hàng không hợp lệ. Hãy tải lại giỏ hàng.");

            using (var priorRequest = new SqlCommand("""
                SELECT o.OrderCode
                FROM dbo.CheckoutRequests r WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Orders o ON o.OrderId=r.OrderId
                WHERE r.UserAccountId=@AccountId AND r.RequestKey=@RequestKey;
                """, connection, transaction))
            {
                priorRequest.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
                priorRequest.Parameters.Add("@RequestKey", SqlDbType.UniqueIdentifier).Value = request.RequestKey;
                var previousOrderCode = priorRequest.ExecuteScalar() as string;
                if (previousOrderCode is not null)
                {
                    transaction.Commit();
                    return new CheckoutResult(true, previousOrderCode, null);
                }
            }

            var items = new List<(int ProductId, string Code, string Name, int Quantity, int Stock, decimal Price, bool Available)>();
            using (var cart = new SqlCommand("""
                SELECT p.ProductId, p.ProductCode, p.ProductName, ci.Quantity,
                       p.StockQuantity - COALESCE(reserved.Quantity, 0), p.SalePrice,
                       CONVERT(BIT, CASE WHEN p.IsActive=1 AND c.IsActive=1 THEN 1 ELSE 0 END)
                FROM dbo.CustomerCartItems ci WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Products p WITH (UPDLOCK, HOLDLOCK) ON p.ProductId=ci.ProductId
                INNER JOIN dbo.Categories c ON c.CategoryId=p.CategoryId
                OUTER APPLY (
                    SELECT SUM(d.Quantity) AS Quantity FROM dbo.OrderDetails d
                    INNER JOIN dbo.Orders o ON o.OrderId=d.OrderId
                    WHERE d.ProductId=p.ProductId AND o.Status IN (N'Chờ duyệt', N'Đã duyệt') AND o.StockReservedAt IS NULL
                ) reserved
                WHERE ci.CustomerId=@CustomerId
                ORDER BY p.ProductId;
                """, connection, transaction))
            {
                cart.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                using var reader = cart.ExecuteReader();
                while (reader.Read())
                    items.Add((reader.GetInt32(0), reader.GetString(1).Trim(), reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetDecimal(5), reader.GetBoolean(6)));
            }

            if (items.Count == 0) return RollbackWithResult(transaction, "Giỏ hàng đang trống hoặc sản phẩm không còn bán.");
            if (items.Any(item => !item.Available))
                return RollbackWithResult(transaction, "Có sản phẩm trong giỏ đã ngừng bán. Hãy xóa sản phẩm đó trước khi đặt hàng.");
            if (items.Any(item => item.Quantity > item.Stock))
                return RollbackWithResult(transaction, "Một sản phẩm trong giỏ không còn đủ số lượng. Hãy cập nhật giỏ hàng.");

            var subtotal = items.Sum(item => item.Price * item.Quantity);
            int? voucherId = null;
            decimal discountAmount = 0;
            string? normalizedVoucherCode = string.IsNullOrWhiteSpace(request.VoucherCode) ? null : request.VoucherCode.Trim();
            if (normalizedVoucherCode is not null)
            {
                using var voucher = new SqlCommand("""
                    SELECT v.VoucherId,v.DiscountAmount,v.MinimumOrderAmount,v.MaximumRedemptions,v.RedeemedCount,v.UsesPerCustomer,
                           v.StartsAt,v.EndsAt,v.IsActive,
                           (SELECT COUNT(*) FROM dbo.VoucherRedemptions vr WITH (UPDLOCK,HOLDLOCK)
                            WHERE vr.VoucherId=v.VoucherId AND vr.CustomerId=@CustomerId)
                    FROM dbo.Vouchers v WITH (UPDLOCK,HOLDLOCK)
                    WHERE v.VoucherCode=@Code;
                    """, connection, transaction);
                voucher.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                voucher.Parameters.Add("@Code", SqlDbType.NVarChar, 50).Value = normalizedVoucherCode;
                using var reader = voucher.ExecuteReader();
                if (!reader.Read())
                {
                    reader.Close();
                    return RollbackWithResult(transaction, "Mã voucher không tồn tại.");
                }
                voucherId = reader.GetInt32(0);
                var discount = reader.GetDecimal(1);
                var minimum = reader.GetDecimal(2);
                var maximum = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
                var redeemed = reader.GetInt32(4);
                var perCustomer = reader.GetInt32(5);
                var startsAt = reader.GetDateTime(6);
                var endsAt = reader.GetDateTime(7);
                var active = reader.GetBoolean(8);
                var customerUses = reader.GetInt32(9);
                var now = DateTime.UtcNow;
                var error = !active ? "Mã voucher hiện không hoạt động."
                    : now < startsAt ? "Mã voucher chưa có hiệu lực."
                    : now >= endsAt ? "Mã voucher đã hết hạn."
                    : maximum is int cap && redeemed >= cap ? "Mã voucher đã hết lượt sử dụng."
                    : customerUses >= perCustomer ? "Bạn đã sử dụng hết lượt của mã voucher này."
                    : subtotal < minimum ? $"Đơn hàng cần đạt {minimum:N0} ₫ để dùng mã này."
                    : null;
                reader.Close();
                if (error is not null) return RollbackWithResult(transaction, error);
                discountAmount = Math.Min(discount, subtotal);
            }

            int addressId;
            if (request.AddressId is int savedAddressId)
            {
                using var address = new SqlCommand("""
                    SELECT AddressId FROM dbo.Addresses WITH (UPDLOCK,HOLDLOCK)
                    WHERE AddressId=@AddressId AND CustomerId=@CustomerId AND IsActive=1;
                    """, connection, transaction);
                address.Parameters.Add("@AddressId", SqlDbType.Int).Value = savedAddressId;
                address.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                var selectedAddress = address.ExecuteScalar();
                if (selectedAddress is null or DBNull)
                    return RollbackWithResult(transaction, "Địa chỉ đã chọn không thuộc tài khoản của bạn. Hãy chọn lại địa chỉ.");
                addressId = Convert.ToInt32(selectedAddress);
            }
            else
            using (var address = new SqlCommand("""
                INSERT dbo.Addresses(CustomerId, RecipientName, Phone, AddressLine, Ward, District, City, IsDefault)
                VALUES(@CustomerId, @RecipientName, @Phone, @AddressLine, @Ward, @District, @City, 0);
                SELECT CONVERT(INT, SCOPE_IDENTITY());
                """, connection, transaction))
            {
                address.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                address.Parameters.Add("@RecipientName", SqlDbType.NVarChar, 120).Value = request.RecipientName.Trim();
                address.Parameters.Add("@Phone", SqlDbType.VarChar, 20).Value = request.Phone.Trim();
                address.Parameters.Add("@AddressLine", SqlDbType.NVarChar, 250).Value = request.AddressLine.Trim();
                address.Parameters.Add("@Ward", SqlDbType.NVarChar, 100).Value = (object?)request.Ward?.Trim() ?? DBNull.Value;
                address.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value = request.District.Trim();
                address.Parameters.Add("@City", SqlDbType.NVarChar, 100).Value = request.City.Trim();
                addressId = (int)address.ExecuteScalar()!;
            }

            var orderCode = "DH" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
            int orderId;
            using (var order = new SqlCommand("""
                INSERT dbo.Orders(OrderCode, CustomerId, AddressId, Status, PaymentMethod, PaymentStatus, Note, StockReservedAt,
                                  VoucherId,VoucherCode,DiscountAmount)
                VALUES(@Code, @CustomerId, @AddressId, N'Chờ duyệt', @PaymentMethod, N'Chưa thu', @Note, NULL,
                       @VoucherId,@VoucherCode,@DiscountAmount);
                SELECT CONVERT(INT, SCOPE_IDENTITY());
                """, connection, transaction))
            {
                order.Parameters.Add("@Code", SqlDbType.VarChar, 20).Value = orderCode;
                order.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                order.Parameters.Add("@AddressId", SqlDbType.Int).Value = addressId;
                order.Parameters.Add("@PaymentMethod", SqlDbType.NVarChar, 30).Value = request.PaymentMethod;
                order.Parameters.Add("@Note", SqlDbType.NVarChar, 500).Value = (object?)request.Note?.Trim() ?? DBNull.Value;
                order.Parameters.Add("@VoucherId", SqlDbType.Int).Value = (object?)voucherId ?? DBNull.Value;
                order.Parameters.Add("@VoucherCode", SqlDbType.NVarChar, 50).Value = (object?)normalizedVoucherCode ?? DBNull.Value;
                var discount = order.Parameters.Add("@DiscountAmount", SqlDbType.Decimal);
                discount.Precision = 18;
                discount.Scale = 2;
                discount.Value = discountAmount;
                orderId = (int)order.ExecuteScalar()!;
            }

            foreach (var item in items)
            {
                int orderDetailId;
                using (var detail = new SqlCommand("""
                    INSERT dbo.OrderDetails(OrderId, ProductId, Quantity, UnitPrice) VALUES(@OrderId, @ProductId, @Quantity, @Price);
                    SELECT CONVERT(INT, SCOPE_IDENTITY());
                    """, connection, transaction))
                {
                    detail.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                    detail.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    detail.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;
                    var price = detail.Parameters.Add("@Price", SqlDbType.Decimal);
                    price.Precision = 18;
                    price.Scale = 2;
                    price.Value = item.Price;
                    orderDetailId = (int)detail.ExecuteScalar()!;
                }
            }

            if (voucherId is int appliedVoucherId)
            {
                using var redemption = new SqlCommand("""
                    INSERT dbo.VoucherRedemptions(VoucherId,CustomerId,OrderId,DiscountAmount,RequestKey)
                    VALUES(@VoucherId,@CustomerId,@OrderId,@DiscountAmount,@RequestKey);
                    UPDATE dbo.Vouchers SET RedeemedCount=RedeemedCount+1 WHERE VoucherId=@VoucherId;
                    """, connection, transaction);
                redemption.Parameters.Add("@VoucherId", SqlDbType.Int).Value = appliedVoucherId;
                redemption.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                redemption.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                redemption.Parameters.Add("@RequestKey", SqlDbType.UniqueIdentifier).Value = request.RequestKey;
                var amount = redemption.Parameters.Add("@DiscountAmount", SqlDbType.Decimal);
                amount.Precision = 18;
                amount.Scale = 2;
                amount.Value = discountAmount;
                redemption.ExecuteNonQuery();
            }

            using (var clear = new SqlCommand("DELETE dbo.CustomerCartItems WHERE CustomerId=@CustomerId;", connection, transaction))
            {
                clear.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                clear.ExecuteNonQuery();
            }
            using (var requestKey = new SqlCommand("INSERT dbo.CheckoutRequests(UserAccountId, RequestKey, OrderId) VALUES(@AccountId, @RequestKey, @OrderId);", connection, transaction))
            {
                requestKey.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
                requestKey.Parameters.Add("@RequestKey", SqlDbType.UniqueIdentifier).Value = request.RequestKey;
                requestKey.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                requestKey.ExecuteNonQuery();
            }
            transaction.Commit();
            return new CheckoutResult(true, orderCode, null);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // Giải thích: Đọc lịch sử đơn hàng và các dòng chi tiết thuộc khách hàng hiện tại.
    public IReadOnlyList<CustomerOrder> GetOrders(int userAccountId)
    {
        const string sql = """
            SELECT o.OrderCode, o.OrderDate, o.Status, o.PaymentMethod, o.PaymentStatus,
                   a.RecipientName, a.Phone,
                   CONCAT(a.AddressLine, CASE WHEN NULLIF(a.Ward,N'') IS NULL THEN N'' ELSE N', '+a.Ward END,
                          N', ',a.District,N', ',a.City), o.CancellationRequestedAt,o.VoucherCode,o.DiscountAmount,
                   p.ProductName, p.ProductCode,
                   COALESCE(NULLIF(p.ImageUrl, N''), CASE c.CategoryName
                     WHEN N'Âm thanh' THEN N'https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=300&q=80'
                     WHEN N'Phụ kiện' THEN N'https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=300&q=80'
                     ELSE N'https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=300&q=80' END),
                   d.Quantity, d.UnitPrice
            FROM dbo.Orders o
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=o.CustomerId
            LEFT JOIN dbo.Addresses a ON a.AddressId=o.AddressId
            LEFT JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
            LEFT JOIN dbo.Products p ON p.ProductId=d.ProductId
            LEFT JOIN dbo.Categories c ON c.CategoryId=p.CategoryId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1
            ORDER BY o.OrderDate DESC, o.OrderId DESC, d.OrderDetailId;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        connection.Open();
        using var reader = command.ExecuteReader();
        var orders = new List<CustomerOrder>();
        string? currentCode = null;
        List<CustomerOrderLine>? currentItems = null;
        DateTime date = default;
        string status = "", paymentMethod = "", paymentStatus = "", recipientName = "", recipientPhone = "", shippingAddress = "";
        DateTime? cancellationRequestedAt = null;
        string? voucherCode = null;
        decimal discountAmount = 0;
        while (reader.Read())
        {
            var code = reader.GetString(0);
            if (code != currentCode)
            {
                if (currentCode is not null)
                    orders.Add(new CustomerOrder(currentCode, date, status, paymentMethod, paymentStatus, recipientName, recipientPhone,
                        shippingAddress, cancellationRequestedAt, voucherCode, discountAmount, currentItems!));
                currentCode = code;
                date = reader.GetDateTime(1);
                status = reader.GetString(2);
                paymentMethod = reader.GetString(3);
                paymentStatus = reader.GetString(4);
                recipientName = reader.IsDBNull(5) ? "" : reader.GetString(5);
                recipientPhone = reader.IsDBNull(6) ? "" : reader.GetString(6);
                shippingAddress = reader.IsDBNull(7) ? "" : reader.GetString(7);
                cancellationRequestedAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8);
                voucherCode = reader.IsDBNull(9) ? null : reader.GetString(9);
                discountAmount = reader.GetDecimal(10);
                currentItems = [];
            }
            if (!reader.IsDBNull(11))
                currentItems!.Add(new CustomerOrderLine(reader.GetString(11), reader.GetString(12).Trim(), reader.GetString(13),
                    reader.GetInt32(14), reader.GetDecimal(15)));
        }
        if (currentCode is not null)
            orders.Add(new CustomerOrder(currentCode, date, status, paymentMethod, paymentStatus, recipientName, recipientPhone,
                shippingAddress, cancellationRequestedAt, voucherCode, discountAmount, currentItems!));
        return orders;
    }

    // Giải thích: Hủy COD hoặc ghi nhận yêu cầu hủy chuyển khoản.
    public CustomerCancellationOutcome RequestOrderCancellation(int userAccountId, string orderCode)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            using var cancel = new SqlCommand("""
                DECLARE @orderId INT, @reserved BIT, @paymentMethod NVARCHAR(30), @voucherId INT, @outcome INT;
                SELECT @orderId=o.OrderId,
                       @reserved=CASE WHEN o.StockReservedAt IS NOT NULL AND o.StockReturnedAt IS NULL THEN 1 ELSE 0 END,
                       @paymentMethod=o.PaymentMethod, @voucherId=o.VoucherId
                FROM dbo.Orders o WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=o.CustomerId AND ua.IsActive=1
                INNER JOIN dbo.Customers c ON c.CustomerId=o.CustomerId AND c.Status=N'Hoạt động'
                WHERE ua.UserAccountId=@AccountId AND o.OrderCode=@Code AND o.Status=N'Chờ duyệt';
                IF @orderId IS NULL BEGIN SELECT 0; RETURN; END;
                IF @paymentMethod=N'Chuyển khoản'
                BEGIN
                    UPDATE dbo.Orders SET CancellationRequestedAt=COALESCE(CancellationRequestedAt,SYSUTCDATETIME()) WHERE OrderId=@orderId;
                    SELECT 2; RETURN;
                END;
                IF @reserved=1
                BEGIN
                    UPDATE p SET StockQuantity=p.StockQuantity+d.Quantity, UpdatedAt=SYSUTCDATETIME()
                    FROM dbo.Products p JOIN dbo.OrderDetails d ON d.ProductId=p.ProductId WHERE d.OrderId=@orderId;
                    DECLARE @returned TABLE (StockAdjustmentId INT, ProductId INT, QuantityChange INT);
                    INSERT dbo.StockAdjustments(ProductId, RequestKey, StockBefore, CountedQuantity, QuantityChange, Reason)
                    OUTPUT inserted.StockAdjustmentId, inserted.ProductId, inserted.QuantityChange INTO @returned
                    SELECT p.ProductId, NEWID(), p.StockQuantity-d.Quantity, p.StockQuantity, d.Quantity,
                           CONCAT(N'Hoàn kho do khách hủy đơn ', o.OrderCode)
                    FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId=d.ProductId JOIN dbo.Orders o ON o.OrderId=d.OrderId
                    WHERE d.OrderId=@orderId;
                    INSERT dbo.InventoryMovements(ProductId, StockAdjustmentId, MovementType, QuantityChange)
                    SELECT ProductId, StockAdjustmentId, 'NHAN_LAI', QuantityChange FROM @returned;
                    UPDATE dbo.Orders SET StockReturnedAt=SYSUTCDATETIME() WHERE OrderId=@orderId;
                END;
                IF @voucherId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.VoucherRedemptions WHERE OrderId=@orderId)
                BEGIN
                    DELETE dbo.VoucherRedemptions WHERE OrderId=@orderId;
                    UPDATE dbo.Vouchers SET RedeemedCount=CASE WHEN RedeemedCount>0 THEN RedeemedCount-1 ELSE 0 END WHERE VoucherId=@voucherId;
                END;
                UPDATE dbo.Orders SET Status=N'Đã hủy' WHERE OrderId=@orderId;
                SELECT 1;
                """, connection, transaction);
            cancel.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
            cancel.Parameters.Add("@Code", SqlDbType.VarChar, 20).Value = orderCode;
            var outcome = Convert.ToInt32(cancel.ExecuteScalar());
            transaction.Commit();
            return outcome switch { 1 => CustomerCancellationOutcome.Cancelled, 2 => CustomerCancellationOutcome.Requested, _ => CustomerCancellationOutcome.Rejected };
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // Giải thích: Tìm mã khách đang hoạt động trong giao dịch hiện tại.
    private static int? GetActiveCustomerId(SqlConnection connection, SqlTransaction transaction, int userAccountId)
    {
        using var command = new SqlCommand("""
            SELECT c.CustomerId FROM dbo.UserAccounts ua
            INNER JOIN dbo.Customers c ON c.CustomerId=ua.CustomerId
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND c.Status=N'Hoạt động';
            """, connection, transaction);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        var result = command.ExecuteScalar();
        return result is null or DBNull ? null : Convert.ToInt32(result);
    }

    // Giải thích: Hoàn tác giao dịch và trả thông báo lỗi.
    private static string? RollbackWith(SqlTransaction transaction, string error)
    {
        transaction.Rollback();
        return error;
    }

    // Giải thích: Hoàn tác giao dịch và trả kết quả đặt hàng thất bại.
    private static CheckoutResult RollbackWithResult(SqlTransaction transaction, string error)
    {
        transaction.Rollback();
        return new CheckoutResult(false, null, error);
    }

    // Giải thích: Hoàn tác giao dịch và trả giá trị đúng/sai.
    private static bool RollbackWithBool(SqlTransaction transaction, bool value)
    {
        transaction.Rollback();
        return value;
    }
}
