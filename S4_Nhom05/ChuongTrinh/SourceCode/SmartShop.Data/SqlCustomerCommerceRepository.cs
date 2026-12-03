using System.Data;
using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

namespace SmartShop.Data;

public sealed class SqlCustomerCommerceRepository(string connectionString) : ICustomerCommerceRepository
{
    public void EnsureSchema()
    {
        const string sql = """
            IF COL_LENGTH(N'dbo.Orders', N'StockReservedAt') IS NULL
                ALTER TABLE dbo.Orders ADD StockReservedAt DATETIME2(0) NULL;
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

    public CustomerProfile? GetProfile(int userAccountId)
    {
        const string sql = """
            SELECT c.FullName, c.Phone
            FROM dbo.UserAccounts ua
            INNER JOIN dbo.Customers c ON c.CustomerId = ua.CustomerId
            WHERE ua.UserAccountId = @AccountId AND ua.IsActive = 1 AND c.Status = N'Hoạt động';
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
        connection.Open();
        using var reader = command.ExecuteReader();
        return reader.Read() ? new CustomerProfile(reader.GetString(0), reader.GetString(1)) : null;
    }

    public IReadOnlyList<ShoppingCartLine> GetCart(int userAccountId)
    {
        const string sql = """
            SELECT p.ProductCode, p.ProductName, c.CategoryName,
                   COALESCE(NULLIF(p.ImageUrl, N''), CASE c.CategoryName
                     WHEN N'Âm thanh' THEN N'https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=900&q=85'
                     WHEN N'Phụ kiện' THEN N'https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=900&q=85'
                     ELSE N'https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=900&q=85' END),
                   p.SalePrice, ci.Quantity, p.StockQuantity, p.IsActive, c.IsActive
            FROM dbo.CustomerCartItems ci
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId = ci.CustomerId
            INNER JOIN dbo.Customers customer ON customer.CustomerId = ci.CustomerId
            INNER JOIN dbo.Products p ON p.ProductId = ci.ProductId
            INNER JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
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
                SELECT ProductId, StockQuantity FROM dbo.Products WITH (UPDLOCK, HOLDLOCK)
                WHERE ProductCode = @Code AND IsActive = 1;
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

    public string? UpdateCartQuantity(int userAccountId, string productCode, int quantity)
    {
        if (quantity is < 1 or > 99) return "Số lượng phải từ 1 đến 99.";
        const string sql = """
            UPDATE ci SET Quantity=@Quantity, UpdatedAt=SYSUTCDATETIME()
            FROM dbo.CustomerCartItems ci
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=ci.CustomerId
            INNER JOIN dbo.Products p ON p.ProductId=ci.ProductId AND p.IsActive=1
            INNER JOIN dbo.Customers c ON c.CustomerId=ci.CustomerId AND c.Status=N'Hoạt động'
            WHERE ua.UserAccountId=@AccountId AND ua.IsActive=1 AND p.ProductCode=@Code AND p.StockQuantity >= @Quantity;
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

    public CheckoutResult PlaceOrder(int userAccountId, CheckoutRequest request)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var customerId = GetActiveCustomerId(connection, transaction, userAccountId);
            if (customerId is null) return RollbackWithResult(transaction, "Không tìm thấy tài khoản khách hàng đang hoạt động.");

            var items = new List<(int ProductId, string Code, string Name, int Quantity, int Stock, decimal Price, bool Available)>();
            using (var cart = new SqlCommand("""
                SELECT p.ProductId, p.ProductCode, p.ProductName, ci.Quantity, p.StockQuantity, p.SalePrice,
                       CONVERT(BIT, CASE WHEN p.IsActive=1 AND c.IsActive=1 THEN 1 ELSE 0 END)
                FROM dbo.CustomerCartItems ci WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Products p WITH (UPDLOCK, HOLDLOCK) ON p.ProductId=ci.ProductId
                INNER JOIN dbo.Categories c ON c.CategoryId=p.CategoryId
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

            int addressId;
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
                INSERT dbo.Orders(OrderCode, CustomerId, AddressId, Status, PaymentMethod, PaymentStatus, Note, StockReservedAt)
                VALUES(@Code, @CustomerId, @AddressId, N'Chờ duyệt', @PaymentMethod, N'Chưa thu', @Note, SYSUTCDATETIME());
                SELECT CONVERT(INT, SCOPE_IDENTITY());
                """, connection, transaction))
            {
                order.Parameters.Add("@Code", SqlDbType.VarChar, 20).Value = orderCode;
                order.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                order.Parameters.Add("@AddressId", SqlDbType.Int).Value = addressId;
                order.Parameters.Add("@PaymentMethod", SqlDbType.NVarChar, 30).Value = request.PaymentMethod;
                order.Parameters.Add("@Note", SqlDbType.NVarChar, 500).Value = (object?)request.Note?.Trim() ?? DBNull.Value;
                orderId = (int)order.ExecuteScalar()!;
            }

            foreach (var item in items)
            {
                using (var reserve = new SqlCommand("""
                    UPDATE dbo.Products SET StockQuantity=StockQuantity-@Quantity, UpdatedAt=SYSUTCDATETIME()
                    WHERE ProductId=@ProductId AND IsActive=1 AND StockQuantity>=@Quantity;
                    SELECT @@ROWCOUNT;
                    """, connection, transaction))
                {
                    reserve.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;
                    reserve.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    if (Convert.ToInt32(reserve.ExecuteScalar()) != 1)
                        return RollbackWithResult(transaction, $"Sản phẩm {item.Name} vừa hết hàng. Vui lòng cập nhật giỏ hàng.");
                }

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
                using var movement = new SqlCommand("""
                    INSERT dbo.InventoryMovements(ProductId, OrderDetailId, MovementType, QuantityChange)
                    VALUES(@ProductId, @OrderDetailId, 'XUAT', @QuantityChange);
                    """, connection, transaction);
                movement.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                movement.Parameters.Add("@OrderDetailId", SqlDbType.Int).Value = orderDetailId;
                movement.Parameters.Add("@QuantityChange", SqlDbType.Int).Value = -item.Quantity;
                movement.ExecuteNonQuery();
            }

            using (var clear = new SqlCommand("DELETE dbo.CustomerCartItems WHERE CustomerId=@CustomerId;", connection, transaction))
            {
                clear.Parameters.Add("@CustomerId", SqlDbType.Int).Value = customerId.Value;
                clear.ExecuteNonQuery();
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

    public IReadOnlyList<CustomerOrder> GetOrders(int userAccountId)
    {
        const string sql = """
            SELECT o.OrderCode, o.OrderDate, o.Status, o.PaymentMethod, o.PaymentStatus,
                   p.ProductName, p.ProductCode,
                   COALESCE(NULLIF(p.ImageUrl, N''), CASE c.CategoryName
                     WHEN N'Âm thanh' THEN N'https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?auto=format&fit=crop&w=300&q=80'
                     WHEN N'Phụ kiện' THEN N'https://images.unsplash.com/photo-1595225476474-87563907a212?auto=format&fit=crop&w=300&q=80'
                     ELSE N'https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=300&q=80' END),
                   d.Quantity, d.UnitPrice
            FROM dbo.Orders o
            INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=o.CustomerId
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
        string status = "", paymentMethod = "", paymentStatus = "";
        while (reader.Read())
        {
            var code = reader.GetString(0);
            if (code != currentCode)
            {
                if (currentCode is not null)
                    orders.Add(new CustomerOrder(currentCode, date, status, paymentMethod, paymentStatus, currentItems!));
                currentCode = code;
                date = reader.GetDateTime(1);
                status = reader.GetString(2);
                paymentMethod = reader.GetString(3);
                paymentStatus = reader.GetString(4);
                currentItems = [];
            }
            if (!reader.IsDBNull(5))
                currentItems!.Add(new CustomerOrderLine(reader.GetString(5), reader.GetString(6).Trim(), reader.GetString(7),
                    reader.GetInt32(8), reader.GetDecimal(9)));
        }
        if (currentCode is not null)
            orders.Add(new CustomerOrder(currentCode, date, status, paymentMethod, paymentStatus, currentItems!));
        return orders;
    }

    public bool CancelPendingOrder(int userAccountId, string orderCode)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            using var cancel = new SqlCommand("""
                DECLARE @orderId INT, @reserved BIT;
                SELECT @orderId=o.OrderId,
                       @reserved=CASE WHEN o.StockReservedAt IS NOT NULL AND o.StockReturnedAt IS NULL THEN 1 ELSE 0 END
                FROM dbo.Orders o WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.UserAccounts ua ON ua.CustomerId=o.CustomerId AND ua.IsActive=1
                INNER JOIN dbo.Customers c ON c.CustomerId=o.CustomerId AND c.Status=N'Hoạt động'
                WHERE ua.UserAccountId=@AccountId AND o.OrderCode=@Code AND o.Status=N'Chờ duyệt';
                IF @orderId IS NULL BEGIN SELECT 0; RETURN; END;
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
                UPDATE dbo.Orders SET Status=N'Đã hủy' WHERE OrderId=@orderId;
                SELECT 1;
                """, connection, transaction);
            cancel.Parameters.Add("@AccountId", SqlDbType.Int).Value = userAccountId;
            cancel.Parameters.Add("@Code", SqlDbType.VarChar, 20).Value = orderCode;
            var changed = Convert.ToInt32(cancel.ExecuteScalar()) == 1;
            transaction.Commit();
            return changed;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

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

    private static string? RollbackWith(SqlTransaction transaction, string error)
    {
        transaction.Rollback();
        return error;
    }

    private static CheckoutResult RollbackWithResult(SqlTransaction transaction, string error)
    {
        transaction.Rollback();
        return new CheckoutResult(false, null, error);
    }
}
