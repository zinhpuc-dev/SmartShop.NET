using System.Globalization;
using Microsoft.Data.SqlClient;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;

namespace SmartShop.Data;

public sealed class SqlAdminRepository(string connectionString) : IAdminRepository
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    // Giải thích: Đọc danh sách khách hàng cho trang quản trị.
    public IReadOnlyList<string[]> GetCustomers() => ReadRows("""
        SELECT CustomerCode, FullName, Email, Status
        FROM dbo.Customers
        ORDER BY CustomerId DESC;
        """, reader => [reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)]);

    // Giải thích: Đọc danh sách đơn, thông tin khách hàng, thanh toán và trạng thái cho Admin.
    public IReadOnlyList<string[]> GetOrders() => ReadRows("""
        SELECT o.OrderCode, c.FullName, o.PaymentMethod, o.Status, o.OrderDate,
               COALESCE(SUM(CONVERT(DECIMAL(18,2),d.Quantity)*d.UnitPrice),0)-o.DiscountAmount,
               CASE WHEN o.StockReturnedAt IS NOT NULL THEN N'Đã nhận lại' ELSE o.PaymentStatus END,
               o.CancellationRequestedAt
        FROM dbo.Orders AS o
        INNER JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId
        LEFT JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
        GROUP BY o.OrderId,o.OrderCode,c.FullName,o.PaymentMethod,o.Status,o.OrderDate,o.DiscountAmount,o.StockReturnedAt,o.PaymentStatus,o.CancellationRequestedAt
        ORDER BY o.OrderDate DESC, o.OrderId DESC;
        """, reader => [
            reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.GetDateTime(4).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), FormatCurrency(reader.GetDecimal(5)), reader.GetString(6),
            reader.IsDBNull(7) ? "" : reader.GetDateTime(7).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
        ]);

    public CustomerOrder? GetOrderDetails(string orderCode)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = new SqlCommand("""
            SELECT o.OrderCode,o.OrderDate,o.Status,o.PaymentMethod,o.PaymentStatus,
                   COALESCE(a.RecipientName,c.FullName),COALESCE(a.Phone,c.Phone),
                   CASE WHEN a.AddressId IS NULL THEN N'' ELSE CONCAT(a.AddressLine,N', ',a.District,N', ',a.City) END,
                   o.CancellationRequestedAt,o.VoucherCode,o.DiscountAmount,o.BankTransactionCode,o.RefundReference,
                   p.ProductName,p.ProductCode,COALESCE(p.ImageUrl,''),d.Quantity,d.UnitPrice
            FROM dbo.Orders o
            INNER JOIN dbo.Customers c ON c.CustomerId=o.CustomerId
            LEFT JOIN dbo.Addresses a ON a.AddressId=o.AddressId
            LEFT JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
            LEFT JOIN dbo.Products p ON p.ProductId=d.ProductId
            WHERE o.OrderCode=@Code
            ORDER BY d.OrderDetailId;
            """, connection);
        command.Parameters.Add("@Code", System.Data.SqlDbType.VarChar, 20).Value = orderCode;
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        var items = new List<CustomerOrderLine>();
        string? code = null;
        DateTime date = default;
        string status = "", paymentMethod = "", paymentStatus = "", recipientName = "", phone = "", address = "";
        DateTime? cancellationRequestedAt = null;
        string? voucherCode = null;
        decimal discountAmount = 0;
        string? bankTransactionCode = null, refundReference = null;
        do
        {
            if (code is null)
            {
                code = reader.GetString(0); date = reader.GetDateTime(1); status = reader.GetString(2);
                paymentMethod = reader.GetString(3); paymentStatus = reader.GetString(4);
                recipientName = reader.GetString(5); phone = reader.GetString(6); address = reader.GetString(7);
                cancellationRequestedAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8);
                voucherCode = reader.IsDBNull(9) ? null : reader.GetString(9); discountAmount = reader.GetDecimal(10);
                bankTransactionCode = reader.IsDBNull(11) ? null : reader.GetString(11);
                refundReference = reader.IsDBNull(12) ? null : reader.GetString(12);
            }
            if (!reader.IsDBNull(13))
                items.Add(new CustomerOrderLine(reader.GetString(13), reader.GetString(14), reader.GetString(15), reader.GetInt32(16), reader.GetDecimal(17)));
        } while (reader.Read());
        return new CustomerOrder(code!, date, status, paymentMethod, paymentStatus, recipientName, phone, address,
            cancellationRequestedAt, voucherCode, discountAmount, items, bankTransactionCode, refundReference);
    }

    // Giải thích: Đọc danh sách phiếu nhập cùng nhà cung cấp.
    public IReadOnlyList<string[]> GetReceipts() => ReadRows("""
        SELECT r.ReceiptCode, s.SupplierName, r.ReceivedAt, r.Status,
               COALESCE(SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitCost), 0),
               COALESCE(STRING_AGG(CONCAT(p.ProductCode, N' · ', p.ProductName, N' (', d.Quantity, N' × ', FORMAT(d.UnitCost, 'N0', 'vi-VN'), N' ₫)'), N'; '), N'Chưa có chi tiết')
        FROM dbo.Receipts AS r
        INNER JOIN dbo.Suppliers AS s ON s.SupplierId = r.SupplierId
        LEFT JOIN dbo.ReceiptDetails AS d ON d.ReceiptId = r.ReceiptId
        LEFT JOIN dbo.Products AS p ON p.ProductId = d.ProductId
        WHERE r.Status <> N'Đã hủy'
        GROUP BY r.ReceiptId, r.ReceiptCode, s.SupplierName, r.ReceivedAt, r.Status
        ORDER BY r.ReceivedAt DESC, r.ReceiptId DESC;
        """, reader => [
            reader.GetString(0), reader.GetString(1), reader.GetDateTime(2).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            FormatCurrency(reader.GetDecimal(4)), reader.GetString(3), reader.GetString(5)
        ]);

    // Giải thích: Đọc lịch sử điều chỉnh tồn kho.
    public IReadOnlyList<string[]> GetAdjustments() => ReadRows("""
        SELECT a.StockAdjustmentId, p.ProductName, a.StockBefore, a.CountedQuantity, a.QuantityChange, a.Reason
        FROM dbo.StockAdjustments AS a
        INNER JOIN dbo.Products AS p ON p.ProductId = a.ProductId
        ORDER BY a.CreatedAt DESC, a.StockAdjustmentId DESC;
        """, reader => [
            $"DC{reader.GetInt32(0):D5}", reader.GetString(1), reader.GetInt32(2).ToString(),
            reader.GetInt32(3).ToString(), reader.GetInt32(4) > 0 ? $"+{reader.GetInt32(4)}" : reader.GetInt32(4).ToString(), reader.GetString(5)
        ]);

    // Giải thích: Đọc nhà cung cấp đang hoạt động.
    public IReadOnlyList<string[]> GetSuppliers() => ReadRows("""
        SELECT SupplierCode, SupplierName FROM dbo.Suppliers WHERE IsActive = 1 ORDER BY SupplierName;
        """, reader => [reader.GetString(0).Trim(), reader.GetString(1)]);

    // Giải thích: Đọc tồn kho và cảnh báo số lượng thấp.
    public IReadOnlyList<string[]> GetInventory() => ReadRows("""
        SELECT ProductCode, ProductName, StockQuantity, StockVersion
        FROM dbo.Products WHERE IsActive = 1 ORDER BY ProductName;
        """, reader => [reader.GetString(0).Trim(), reader.GetString(1), reader.GetInt32(2).ToString(), Convert.ToBase64String((byte[])reader[3])]);

    // Giải thích: Đọc danh mục sản phẩm đang hoạt động.
    public IReadOnlyList<string[]> GetCategories() => ReadRows("""
        SELECT CategoryName FROM dbo.Categories WHERE IsActive = 1 ORDER BY CategoryName;
        """, reader => [reader.GetString(0)]);

    // Giải thích: Đọc nhật ký thao tác quản trị.
    public IReadOnlyList<string[]> GetAuditHistory() => ReadRows("""
        SELECT TOP (500) OccurredAt, Actor, EntityType, EntityCode, Action, FromState, ToState, COALESCE(Details, N'')
        FROM dbo.AdminAuditLogs
        WHERE NOT (EntityType = N'Phiếu nhập' AND (ToState = N'Đã hủy' OR Action LIKE N'%hủy%'))
        ORDER BY AdminAuditLogId DESC;
        """, reader => [reader.GetDateTime(0).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), reader.GetString(1),
            reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7)]);

    // Giải thích: Ghi một sự kiện thao tác Admin vào nhật ký.
    public void LogAdminAction(string actor, string entityType, string entityCode, string action, string fromState, string toState, string? details)
    {
        const string sql = """
            INSERT dbo.AdminAuditLogs (Actor, EntityType, EntityCode, Action, FromState, ToState, Details)
            VALUES (@Actor, @EntityType, @EntityCode, @Action, @FromState, @ToState, @Details);
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Actor", System.Data.SqlDbType.NVarChar, 120).Value = actor;
        command.Parameters.Add("@EntityType", System.Data.SqlDbType.NVarChar, 40).Value = entityType;
        command.Parameters.Add("@EntityCode", System.Data.SqlDbType.NVarChar, 40).Value = entityCode;
        command.Parameters.Add("@Action", System.Data.SqlDbType.NVarChar, 80).Value = action;
        command.Parameters.Add("@FromState", System.Data.SqlDbType.NVarChar, 100).Value = fromState;
        command.Parameters.Add("@ToState", System.Data.SqlDbType.NVarChar, 100).Value = toState;
        command.Parameters.Add("@Details", System.Data.SqlDbType.NVarChar, 500).Value = (object?)details ?? DBNull.Value;
        connection.Open(); command.ExecuteNonQuery();
    }

    // Giải thích: Bổ sung cột, bảng và chỉ mục cần thiết cho luồng đơn hàng.
    public void EnsureWorkflowSchema()
    {
        const string sql = """
            IF COL_LENGTH('dbo.Products','ListPrice') IS NULL EXEC(N'ALTER TABLE dbo.Products ADD ListPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_ListPrice DEFAULT(0) WITH VALUES');
            EXEC(N'UPDATE dbo.Products SET ListPrice=SalePrice WHERE ListPrice=0 AND SalePrice>0');
            IF COL_LENGTH('dbo.Orders','PaymentStatus') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD PaymentStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_PaymentStatus DEFAULT N''Chưa thu'' WITH VALUES');
            IF COL_LENGTH('dbo.Orders','BankTransactionCode') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD BankTransactionCode VARCHAR(80) NULL');
            IF COL_LENGTH('dbo.Orders','StockReturnedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD StockReturnedAt DATETIME2(0) NULL');
            IF COL_LENGTH('dbo.Orders','StockReservedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD StockReservedAt DATETIME2(0) NULL');
               IF COL_LENGTH('dbo.Orders','CancellationRequestedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD CancellationRequestedAt DATETIME2(0) NULL');
               IF COL_LENGTH('dbo.Orders','RefundReference') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD RefundReference VARCHAR(80) NULL');
               IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'UX_Orders_BankTransactionCode' AND object_id=OBJECT_ID(N'dbo.Orders'))
                   CREATE UNIQUE INDEX UX_Orders_BankTransactionCode ON dbo.Orders(BankTransactionCode) WHERE BankTransactionCode IS NOT NULL;
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name='CK_Orders_Status') EXEC(N'ALTER TABLE dbo.Orders DROP CONSTRAINT CK_Orders_Status');
            EXEC(N'ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Status CHECK (Status IN (N''Chờ duyệt'',N''Đã duyệt'',N''Đang giao'',N''Hoàn thành'',N''Đã hủy'',N''Giao thất bại''))');
            IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name='CK_Orders_PaymentStatus')
              EXEC(N'ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_PaymentStatus CHECK (PaymentStatus IN (N''Chưa thu'',N''Đã thu''))');
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name='CK_Receipts_Status') EXEC(N'ALTER TABLE dbo.Receipts DROP CONSTRAINT CK_Receipts_Status');
            EXEC(N'ALTER TABLE dbo.Receipts ADD CONSTRAINT CK_Receipts_Status CHECK (Status IN (N''Chờ duyệt'',N''Hoàn thành'',N''Đã hủy'',N''Từ chối''))');
            IF OBJECT_ID(N'dbo.AdminAuditLogs', N'U') IS NULL
              CREATE TABLE dbo.AdminAuditLogs (
                AdminAuditLogId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AdminAuditLogs PRIMARY KEY,
                OccurredAt DATETIME2(0) NOT NULL CONSTRAINT DF_AdminAuditLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
                Actor NVARCHAR(120) NOT NULL, EntityType NVARCHAR(40) NOT NULL, EntityCode NVARCHAR(40) NOT NULL,
                Action NVARCHAR(80) NOT NULL, FromState NVARCHAR(100) NOT NULL, ToState NVARCHAR(100) NOT NULL, Details NVARCHAR(500) NULL);
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open(); command.ExecuteNonQuery();
        using var snapshot = new SqlCommand("""
            INSERT dbo.AdminAuditLogs (Actor, EntityType, EntityCode, Action, FromState, ToState, Details)
            SELECT N'Hệ thống', N'Phiếu nhập', r.ReceiptCode, N'Ghi nhận trạng thái ban đầu', N'—', r.Status,
                   N'Ảnh chụp hiện trạng khi bật nhật ký; không suy đoán thời điểm của trạng thái cũ.'
            FROM dbo.Receipts r WHERE NOT EXISTS (SELECT 1 FROM dbo.AdminAuditLogs a WHERE a.EntityType=N'Phiếu nhập' AND a.EntityCode=r.ReceiptCode AND a.Action=N'Ghi nhận trạng thái ban đầu')
            UNION ALL
            SELECT N'Hệ thống', N'Đơn hàng', o.OrderCode, N'Ghi nhận trạng thái ban đầu', N'—', o.Status,
                   N'Ảnh chụp hiện trạng khi bật nhật ký; không suy đoán các bước trước đó.'
            FROM dbo.Orders o WHERE NOT EXISTS (SELECT 1 FROM dbo.AdminAuditLogs a WHERE a.EntityType=N'Đơn hàng' AND a.EntityCode=o.OrderCode AND a.Action=N'Ghi nhận trạng thái ban đầu')
            UNION ALL
            SELECT N'Hệ thống', N'Khách hàng', c.CustomerCode, N'Ghi nhận trạng thái ban đầu', N'—', c.Status,
                   N'Ảnh chụp trạng thái tài khoản khi bật nhật ký.'
            FROM dbo.Customers c WHERE NOT EXISTS (SELECT 1 FROM dbo.AdminAuditLogs a WHERE a.EntityType=N'Khách hàng' AND a.EntityCode=c.CustomerCode AND a.Action=N'Ghi nhận trạng thái ban đầu');
            """, connection);
        snapshot.ExecuteNonQuery();
        using var stockHistory = new SqlCommand("""
            INSERT dbo.AdminAuditLogs (OccurredAt, Actor, EntityType, EntityCode, Action, FromState, ToState, Details)
            SELECT a.CreatedAt, N'Hệ thống', N'Phiếu kiểm kê',
                   CONCAT('DC', RIGHT('00000' + CONVERT(VARCHAR(10), a.StockAdjustmentId), 5)),
                   N'Điều chỉnh tồn kho', COALESCE(CONVERT(NVARCHAR(100), a.StockBefore), N'—'),
                   COALESCE(CONVERT(NVARCHAR(100), a.CountedQuantity), N'—'), CONCAT(p.ProductName, N': ', a.Reason)
            FROM dbo.StockAdjustments a JOIN dbo.Products p ON p.ProductId=a.ProductId
            WHERE NOT EXISTS (SELECT 1 FROM dbo.AdminAuditLogs h WHERE h.EntityType=N'Phiếu kiểm kê'
                AND h.EntityCode=CONCAT('DC', RIGHT('00000' + CONVERT(VARCHAR(10), a.StockAdjustmentId), 5))
                AND h.Action=N'Điều chỉnh tồn kho');
            """, connection);
        stockHistory.ExecuteNonQuery();
    }

    // Giải thích: Tạo sản phẩm mới sau khi kiểm tra danh mục và giá.
    public string? CreateProduct(string name, string category, decimal listPrice, decimal salePrice, string? description)
    {
        const string sql = """
            DECLARE @categoryId INT = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = @Category AND IsActive = 1);
            IF @categoryId IS NULL THROW 51010, 'Category was not found.', 1;
            DECLARE @sequence INT = NEXT VALUE FOR dbo.ProductCodeSequence;
            DECLARE @code CHAR(8) = 'SP' + RIGHT('000000' + CONVERT(VARCHAR(6), @sequence), 6);
            INSERT dbo.Products (ProductCode, CategoryId, ProductName, Description, ListPrice, SalePrice, CostPrice, StockQuantity, IsActive)
            VALUES (@code, @categoryId, @Name, @Description, @ListPrice, @SalePrice, 0, 0, 1);
            SELECT RTRIM(@code);
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, name, category, listPrice, salePrice, description);
        connection.Open();
        return command.ExecuteScalar() as string;
    }

    // Giải thích: Duyệt hoặc từ chối phiếu nhập đang chờ.
    public bool ReviewReceipt(string receiptCode, bool approve)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
        try
        {
            const string sql = """
                DECLARE @receiptId INT;
                SELECT @receiptId = ReceiptId FROM dbo.Receipts WITH (UPDLOCK, ROWLOCK)
                WHERE ReceiptCode = @Code AND Status = N'Chờ duyệt';
                IF @receiptId IS NULL RETURN;
                IF @Approve = 0
                BEGIN UPDATE dbo.Receipts SET Status = N'Từ chối' WHERE ReceiptId = @receiptId; SELECT 1; RETURN; END;
                UPDATE p SET StockQuantity = p.StockQuantity + d.Quantity, CostPrice = d.UnitCost, UpdatedAt = SYSUTCDATETIME()
                FROM dbo.Products p INNER JOIN dbo.ReceiptDetails d ON d.ProductId = p.ProductId WHERE d.ReceiptId = @receiptId;
                INSERT dbo.InventoryMovements (ProductId, ReceiptDetailId, MovementType, QuantityChange)
                SELECT ProductId, ReceiptDetailId, 'NHAP', Quantity FROM dbo.ReceiptDetails WHERE ReceiptId = @receiptId;
                UPDATE dbo.Receipts SET Status = N'Hoàn thành' WHERE ReceiptId = @receiptId;
                SELECT 1;
                """;
            using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@Code", receiptCode);
            command.Parameters.AddWithValue("@Approve", approve);
            var changed = Convert.ToInt32(command.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture) == 1;
            transaction.Commit();
            return changed;
        }
        catch { transaction.Rollback(); throw; }
    }

    // Giải thích: Duyệt đơn và ghi thông tin thanh toán chuyển khoản nếu có.
    public void ApproveOrder(string orderCode, string? bankReference) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Chờ duyệt') THROW 51020, 'Order is not pending.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND PaymentMethod=N'Chuyển khoản' AND NULLIF(LTRIM(RTRIM(@reference)), '') IS NULL) THROW 51024, 'Bank reference is required.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId<>@id AND BankTransactionCode=@reference) THROW 51028, 'Bank reference already used.', 1;
        UPDATE dbo.Orders SET Status=N'Đã duyệt', PaymentStatus=CASE WHEN PaymentMethod=N'Chuyển khoản' THEN N'Đã thu' ELSE N'Chưa thu' END,
          BankTransactionCode=@reference, CancellationRequestedAt=NULL WHERE OrderId=@id;
        """, bankReference);

    // Giải thích: Kiểm tra điều kiện giao, trừ tồn và chuyển đơn sang đang giao.
    public void StartShipping(string orderCode) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Đã duyệt') THROW 51020, 'Order is not approved.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND PaymentMethod=N'Chuyển khoản' AND PaymentStatus<>N'Đã thu') THROW 51025, 'Transfer must be paid before shipping.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND StockReservedAt IS NULL)
        BEGIN
            IF EXISTS (SELECT 1 FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId=d.ProductId
                       WHERE d.OrderId=@id AND (p.StockQuantity < d.Quantity OR p.IsActive=0)) THROW 51021, 'Insufficient stock.', 1;
            UPDATE p SET StockQuantity=p.StockQuantity-d.Quantity, UpdatedAt=SYSUTCDATETIME()
            FROM dbo.Products p JOIN dbo.OrderDetails d ON d.ProductId=p.ProductId WHERE d.OrderId=@id AND p.StockQuantity>=d.Quantity;
            IF @@ROWCOUNT<>(SELECT COUNT(*) FROM dbo.OrderDetails WHERE OrderId=@id) THROW 51021, 'Insufficient stock.', 1;
            INSERT dbo.InventoryMovements(ProductId, OrderDetailId, MovementType, QuantityChange)
            SELECT ProductId, OrderDetailId, 'XUAT', -Quantity FROM dbo.OrderDetails WHERE OrderId=@id;
        END;
        UPDATE dbo.Orders SET Status=N'Đang giao', StockReservedAt=COALESCE(StockReservedAt,SYSUTCDATETIME()) WHERE OrderId=@id;
        """);

    // Giải thích: Hoàn thành đơn và xác nhận thu COD nếu cần.
    public void CompleteOrder(string orderCode, bool confirmCodPayment) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Đang giao') THROW 51020, 'Order is not shipping.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND PaymentMethod=N'COD' AND @confirm=0) THROW 51022, 'Confirm COD payment.', 1;
        UPDATE dbo.Orders SET Status=N'Hoàn thành', PaymentStatus=N'Đã thu' WHERE OrderId=@id;
        """, confirmCodPayment);

    // Giải thích: Ghi nhận đơn giao thất bại.
    public void FailOrder(string orderCode) => RunOrderCommand(orderCode, "UPDATE dbo.Orders SET Status=N'Giao thất bại' WHERE OrderId=@id AND Status=N'Đang giao'; IF @@ROWCOUNT=0 THROW 51020, 'Order is not shipping.', 1;");
    // Giải thích: Hủy đơn và xử lý hoàn kho, voucher, tiền theo trạng thái.
    public void CancelPendingOrder(string orderCode, string? refundReference) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Chờ duyệt' AND CancellationRequestedAt IS NOT NULL)
            THROW 51026, 'Cancellation has not been requested.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND PaymentStatus=N'Đã thu' AND NULLIF(LTRIM(RTRIM(@reference)), '') IS NULL) THROW 51027, 'Refund reference is required.', 1;
        DECLARE @voucherId INT=(SELECT VoucherId FROM dbo.Orders WHERE OrderId=@id);
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND StockReservedAt IS NOT NULL AND StockReturnedAt IS NULL)
        BEGIN
            UPDATE p SET StockQuantity=p.StockQuantity+d.Quantity, UpdatedAt=SYSUTCDATETIME()
            FROM dbo.Products p JOIN dbo.OrderDetails d ON d.ProductId=p.ProductId WHERE d.OrderId=@id;
            DECLARE @returned TABLE (StockAdjustmentId INT, ProductId INT, QuantityChange INT);
            INSERT dbo.StockAdjustments(ProductId, RequestKey, StockBefore, CountedQuantity, QuantityChange, Reason)
            OUTPUT inserted.StockAdjustmentId, inserted.ProductId, inserted.QuantityChange INTO @returned
            SELECT p.ProductId, NEWID(), p.StockQuantity-d.Quantity, p.StockQuantity, d.Quantity,
                   CONCAT(N'Hoàn kho do hủy đơn ', o.OrderCode)
            FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId=d.ProductId JOIN dbo.Orders o ON o.OrderId=d.OrderId
            WHERE d.OrderId=@id;
            INSERT dbo.InventoryMovements(ProductId, StockAdjustmentId, MovementType, QuantityChange)
            SELECT ProductId, StockAdjustmentId, 'NHAN_LAI', QuantityChange FROM @returned;
            UPDATE dbo.Orders SET StockReturnedAt=SYSUTCDATETIME() WHERE OrderId=@id;
        END;
        IF @voucherId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.VoucherRedemptions WHERE OrderId=@id)
        BEGIN
            DELETE dbo.VoucherRedemptions WHERE OrderId=@id;
            UPDATE dbo.Vouchers SET RedeemedCount=CASE WHEN RedeemedCount>0 THEN RedeemedCount-1 ELSE 0 END WHERE VoucherId=@voucherId;
        END;
        UPDATE dbo.Orders SET Status=N'Đã hủy', RefundReference=NULLIF(LTRIM(RTRIM(@reference)), '') WHERE OrderId=@id;
        """, refundReference);

    // Giải thích: Từ chối yêu cầu hủy, giữ đơn ở trạng thái chờ duyệt.
    public void RejectCancellationRequest(string orderCode) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Chờ duyệt' AND CancellationRequestedAt IS NOT NULL)
            THROW 51020, 'Cancellation request is not pending.', 1;
        UPDATE dbo.Orders SET CancellationRequestedAt=NULL WHERE OrderId=@id;
        """);

    // Giải thích: Từ chối đơn chờ duyệt theo điều kiện thanh toán.
    public void RejectPendingOrder(string orderCode) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Chờ duyệt' AND PaymentStatus=N'Chưa thu' AND CancellationRequestedAt IS NULL)
            THROW 51020, 'Order is not eligible for rejection.', 1;
        DECLARE @voucherId INT=(SELECT VoucherId FROM dbo.Orders WHERE OrderId=@id);
        IF @voucherId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.VoucherRedemptions WHERE OrderId=@id)
        BEGIN
            DELETE dbo.VoucherRedemptions WHERE OrderId=@id;
            UPDATE dbo.Vouchers SET RedeemedCount=CASE WHEN RedeemedCount>0 THEN RedeemedCount-1 ELSE 0 END WHERE VoucherId=@voucherId;
        END;
        UPDATE dbo.Orders SET Status=N'Đã hủy' WHERE OrderId=@id;
        """);

    // Giải thích: Nhận lại hàng của đơn giao thất bại theo khóa chống lặp.
    public void RestockFailedOrder(string orderCode) => RunOrderCommand(orderCode, """
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND Status=N'Giao thất bại') THROW 51020, 'Order is not failed.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND StockReturnedAt IS NOT NULL) THROW 51023, 'Stock already returned.', 1;
        DECLARE @returned TABLE (StockAdjustmentId INT, ProductId INT, QuantityChange INT);
        UPDATE p SET StockQuantity=p.StockQuantity+d.Quantity, UpdatedAt=SYSUTCDATETIME()
        FROM dbo.Products p JOIN dbo.OrderDetails d ON d.ProductId=p.ProductId WHERE d.OrderId=@id;
        INSERT dbo.StockAdjustments(ProductId, RequestKey, StockBefore, CountedQuantity, QuantityChange, Reason)
        OUTPUT inserted.StockAdjustmentId, inserted.ProductId, inserted.QuantityChange INTO @returned
        SELECT p.ProductId, NEWID(), p.StockQuantity-d.Quantity, p.StockQuantity, d.Quantity, CONCAT(N'Nhận lại hàng đơn ', o.OrderCode)
        FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId=d.ProductId JOIN dbo.Orders o ON o.OrderId=d.OrderId WHERE o.OrderId=@id;
        INSERT dbo.InventoryMovements(ProductId, StockAdjustmentId, MovementType, QuantityChange)
        SELECT ProductId, StockAdjustmentId, 'NHAN_LAI', QuantityChange FROM @returned;
        UPDATE dbo.Orders SET StockReturnedAt=SYSUTCDATETIME() WHERE OrderId=@id;
        """);

    // Giải thích: Chạy thay đổi trạng thái đơn trong giao dịch SQL.
    private void RunOrderCommand(string orderCode, string sql, object? value = null)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
        using var command = new SqlCommand("DECLARE @id INT=(SELECT OrderId FROM dbo.Orders WITH (UPDLOCK,ROWLOCK) WHERE OrderCode=@code); IF @id IS NULL THROW 51020, 'Order not found.', 1; " + sql, connection, transaction);
        command.Parameters.AddWithValue("@code", orderCode);
        command.Parameters.AddWithValue("@reference", value is string reference ? reference : (object)DBNull.Value);
        command.Parameters.AddWithValue("@confirm", value is bool confirm && confirm);
        command.ExecuteNonQuery(); transaction.Commit();
    }

    // Giải thích: Cập nhật thông tin và giá sản phẩm hiện có.
    public bool UpdateProduct(string productCode, string name, string category, decimal listPrice, decimal salePrice, string? description)
    {
        const string sql = """
            UPDATE p SET ProductName = @Name, CategoryId = c.CategoryId, ListPrice = @ListPrice, SalePrice = @SalePrice,
                         Description = @Description, UpdatedAt = SYSUTCDATETIME()
            FROM dbo.Products p INNER JOIN dbo.Categories c ON c.CategoryName = @Category AND c.IsActive = 1
            WHERE p.ProductCode = @ProductCode AND p.IsActive = 1;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Name", name);
        command.Parameters.AddWithValue("@Category", category);
        command.Parameters.AddWithValue("@ListPrice", listPrice);
        command.Parameters.AddWithValue("@SalePrice", salePrice);
        command.Parameters.AddWithValue("@Description", (object?)description ?? DBNull.Value);
        command.Parameters.AddWithValue("@ProductCode", productCode);
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    public bool SetProductActive(string productCode, bool active)
    {
        const string sql = """
            UPDATE dbo.Products
            SET IsActive = @Active, UpdatedAt = SYSUTCDATETIME()
            WHERE ProductCode = @ProductCode;
            SELECT @@ROWCOUNT;
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Active", System.Data.SqlDbType.Bit).Value = active;
        command.Parameters.Add("@ProductCode", System.Data.SqlDbType.VarChar, 8).Value = productCode;
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    // Giải thích: Gắn tham số có kiểu dữ liệu cho lệnh SQL sản phẩm.
    private static void AddProductParameters(SqlCommand command, string name, string category, decimal listPrice, decimal salePrice, string? description)
    {
        command.Parameters.AddWithValue("@Name", name);
        command.Parameters.AddWithValue("@Category", category);
        command.Parameters.Add("@ListPrice", System.Data.SqlDbType.Decimal).Value = listPrice;
        command.Parameters["@ListPrice"].Precision = 18;
        command.Parameters["@ListPrice"].Scale = 2;
        command.Parameters.Add("@SalePrice", System.Data.SqlDbType.Decimal).Value = salePrice;
        command.Parameters["@SalePrice"].Precision = 18;
        command.Parameters["@SalePrice"].Scale = 2;
        command.Parameters.Add("@Description", System.Data.SqlDbType.NVarChar, 1000).Value = (object?)description ?? DBNull.Value;
    }

    // Giải thích: Khóa hoặc mở khóa tài khoản khách hàng.
    public bool SetCustomerLocked(string customerCode, bool locked)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            const string sql = """
                UPDATE c SET Status = @Status
                FROM dbo.Customers c WHERE c.CustomerCode = @Code;
                DECLARE @changed INT = @@ROWCOUNT;
                IF @changed = 0 BEGIN SELECT CAST(0 AS BIT); RETURN; END;
                UPDATE ua SET IsActive = @IsActive
                FROM dbo.UserAccounts ua
                INNER JOIN dbo.Customers c ON c.CustomerId = ua.CustomerId
                WHERE c.CustomerCode = @Code;
                SELECT CAST(1 AS BIT);
                """;
            using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@Status", locked ? "Đang khóa" : "Hoạt động");
            command.Parameters.AddWithValue("@IsActive", !locked);
            command.Parameters.AddWithValue("@Code", customerCode);
            var changed = Convert.ToBoolean(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            transaction.Commit();
            return changed;
        }
        catch { transaction.Rollback(); throw; }
    }

    // Giải thích: Tạo phiếu nhập, ghi chi tiết và tăng tồn trong cùng giao dịch.
    public string? RecordReceipt(Guid requestKey, string supplierCode, string productCode, int quantity, decimal unitCost, DateTime receivedAt)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
        try
        {
            using (var existing = new SqlCommand("SELECT ReceiptCode FROM dbo.Receipts WHERE RequestKey = @Key;", connection, transaction))
            {
                existing.Parameters.AddWithValue("@Key", requestKey);
                var prior = existing.ExecuteScalar();
                if (prior is string code) { transaction.Commit(); return code; }
            }

            const string insertReceipt = """
                DECLARE @supplierId INT = (SELECT SupplierId FROM dbo.Suppliers WHERE SupplierCode = @SupplierCode AND IsActive = 1);
                DECLARE @productId INT = (SELECT ProductId FROM dbo.Products WHERE ProductCode = @ProductCode AND IsActive = 1);
                IF @supplierId IS NULL OR @productId IS NULL THROW 50011, 'Supplier or product was not found.', 1;
                DECLARE @temporaryCode VARCHAR(20) = 'TMP' + UPPER(LEFT(REPLACE(CONVERT(VARCHAR(36), @RequestKey), '-', ''), 17));
                INSERT dbo.Receipts (ReceiptCode, RequestKey, SupplierId, Status, ReceivedAt)
                VALUES (@temporaryCode, @RequestKey, @supplierId, N'Hoàn thành', @ReceivedAt);
                DECLARE @receiptId INT = CONVERT(INT, SCOPE_IDENTITY());
                DECLARE @receiptCode VARCHAR(20) = 'PN' + RIGHT('000000000000000000' + CONVERT(VARCHAR(18), @receiptId), 18);
                UPDATE dbo.Receipts SET ReceiptCode = @receiptCode WHERE ReceiptId = @receiptId;
                INSERT dbo.ReceiptDetails (ReceiptId, ProductId, Quantity, UnitCost)
                VALUES (@receiptId, @productId, @Quantity, @UnitCost);
                DECLARE @detailId INT = CONVERT(INT, SCOPE_IDENTITY());
                UPDATE dbo.Products SET StockQuantity=StockQuantity+@Quantity, UpdatedAt=SYSUTCDATETIME() WHERE ProductId=@productId;
                INSERT dbo.InventoryMovements(ProductId, ReceiptDetailId, MovementType, QuantityChange)
                VALUES(@productId,@detailId,'NHAP',@Quantity);
                SELECT @receiptCode;
                """;
            using var insert = new SqlCommand(insertReceipt, connection, transaction);
            insert.Parameters.AddWithValue("@SupplierCode", supplierCode);
            insert.Parameters.AddWithValue("@ProductCode", productCode);
            insert.Parameters.AddWithValue("@RequestKey", requestKey);
            insert.Parameters.AddWithValue("@ReceivedAt", receivedAt);
            insert.Parameters.AddWithValue("@Quantity", quantity);
            insert.Parameters.AddWithValue("@UnitCost", unitCost);
            var receiptCode = (string)insert.ExecuteScalar()!;

            transaction.Commit();
            return receiptCode;
        }
        catch { transaction.Rollback(); throw; }
    }

    // Giải thích: Điều chỉnh tồn theo kết quả kiểm kê và rowversion.
    public bool AdjustStock(Guid requestKey, string productCode, int countedQuantity, string reason, byte[] expectedVersion)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
        try
        {
            const string sql = """
                IF EXISTS (SELECT 1 FROM dbo.StockAdjustments WHERE RequestKey = @RequestKey) RETURN;
                DECLARE @productId INT, @before INT, @currentVersion BINARY(8);
                SELECT @productId = ProductId, @before = StockQuantity, @currentVersion = StockVersion
                FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                WHERE ProductCode = @ProductCode AND IsActive = 1;
                IF @productId IS NULL THROW 50012, 'Product was not found.', 1;
                IF @currentVersion <> @ExpectedVersion THROW 50013, 'Stock changed during inventory count.', 1;
                IF @before = @CountedQuantity THROW 50014, 'Counted stock matches current stock.', 1;
                DECLARE @change INT = @CountedQuantity - @before;
                INSERT dbo.StockAdjustments (ProductId, RequestKey, ExpectedStockVersion, StockBefore, CountedQuantity, QuantityChange, Reason)
                VALUES (@productId, @RequestKey, @ExpectedVersion, @before, @CountedQuantity, @change, @Reason);
                DECLARE @adjustmentId INT = CONVERT(INT, SCOPE_IDENTITY());
                UPDATE dbo.Products SET StockQuantity = @CountedQuantity, UpdatedAt = SYSUTCDATETIME() WHERE ProductId = @productId;
                INSERT dbo.InventoryMovements (ProductId, StockAdjustmentId, MovementType, QuantityChange)
                VALUES (@productId, @adjustmentId, 'DIEU_CHINH', @change);
                """;
            using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@ProductCode", productCode);
            command.Parameters.AddWithValue("@CountedQuantity", countedQuantity);
            command.Parameters.AddWithValue("@Reason", reason);
            command.Parameters.AddWithValue("@ExpectedVersion", expectedVersion);
            command.Parameters.AddWithValue("@RequestKey", requestKey);
            command.ExecuteNonQuery();
            transaction.Commit();
            return true;
        }
        catch (SqlException exception) when (exception.Number == 50014) { transaction.Rollback(); return false; }
        catch { transaction.Rollback(); throw; }
    }

    // Giải thích: Đếm tổng số khách hàng.
    public int CountCustomers() => ExecuteCount("SELECT COUNT(*) FROM dbo.Customers;");

    // Giải thích: Đếm đơn đang chờ duyệt.
    public int CountPendingOrders() => ExecuteCount("SELECT COUNT(*) FROM dbo.Orders WHERE Status = N'Chờ duyệt';");

    public (decimal Revenue, int CompletedOrders, int PendingReceipts, int LockedCustomers) GetOverviewStats()
    {
        const string sql = """
            DECLARE @monthStart DATE = DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1);
            SELECT
              COALESCE((SELECT SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitPrice)
                        FROM dbo.Orders o JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
                        WHERE o.Status=N'Hoàn thành' AND o.OrderDate >= @monthStart), 0),
              (SELECT COUNT(*) FROM dbo.Orders WHERE Status=N'Hoàn thành' AND OrderDate >= @monthStart),
              (SELECT COUNT(*) FROM dbo.Receipts WHERE Status=N'Chờ duyệt'),
              (SELECT COUNT(*) FROM dbo.Customers WHERE Status=N'Đang khóa');
            """;
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open(); using var reader = command.ExecuteReader(); reader.Read();
        return (reader.GetDecimal(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
    }

    // Giải thích: Tổng hợp doanh thu đơn hoàn thành sau khi trừ voucher.
    public AdminReportTotals GetRevenue(DateOnly from, DateOnly to) => GetTotals("""
        SELECT COALESCE(SUM(OrderTotal),0),COUNT(*)
        FROM (
            SELECT o.OrderId,SUM(CONVERT(DECIMAL(18,2),d.Quantity)*d.UnitPrice)-o.DiscountAmount AS OrderTotal
            FROM dbo.Orders o INNER JOIN dbo.OrderDetails d ON d.OrderId=o.OrderId
            WHERE o.Status=N'Hoàn thành' AND o.OrderDate>=@From AND o.OrderDate<@ToExclusive
            GROUP BY o.OrderId,o.DiscountAmount
        ) completedOrders;
        """, from, to);

    // Giải thích: Tổng hợp chi phí phiếu nhập đã hoàn thành.
    public AdminReportTotals GetPurchaseCosts(DateOnly from, DateOnly to) => GetTotals("""
        SELECT COALESCE(SUM(CONVERT(DECIMAL(18,2), d.Quantity) * d.UnitCost), 0), COUNT(DISTINCT r.ReceiptId)
        FROM dbo.Receipts AS r
        INNER JOIN dbo.ReceiptDetails AS d ON d.ReceiptId = r.ReceiptId
        WHERE r.Status = N'Hoàn thành' AND r.ReceivedAt >= @From AND r.ReceivedAt < @ToExclusive;
        """, from, to);

    // Giải thích: Thực thi truy vấn và ánh xạ dòng SQL sang dữ liệu hiển thị.
    private IReadOnlyList<string[]> ReadRows(string sql, Func<SqlDataReader, string[]> map)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();
        using var reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read()) rows.Add(map(reader));
        return rows;
    }

    // Giải thích: Thực thi truy vấn trả về số đếm.
    private int ExecuteCount(string sql)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    // Giải thích: Thực thi truy vấn tổng hợp theo khoảng ngày.
    private AdminReportTotals GetTotals(string sql, DateOnly from, DateOnly to)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@From", System.Data.SqlDbType.Date).Value = from.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@ToExclusive", System.Data.SqlDbType.Date).Value = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        connection.Open();
        using var reader = command.ExecuteReader();
        reader.Read();
        return new AdminReportTotals(reader.GetDecimal(0), reader.GetInt32(1));
    }

    // Giải thích: Định dạng tiền theo văn hóa tiếng Việt.
    private static string FormatCurrency(decimal amount) => $"{amount.ToString("N0", VietnameseCulture)} ₫";
}
