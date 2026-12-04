/*
  SmartShop - SQL Server database and demo seed
  Run with SQL Server Management Studio or sqlcmd.
  Demo records are for development only. Never use these accounts/data in production.
*/
-- Khởi tạo schema nghiệp vụ, ràng buộc, chỉ mục và dữ liệu mẫu của SmartShop.
-- Các nhóm bảng: danh tính/khách hàng, danh mục/sản phẩm, đơn/khuyến mãi, nhập kho và nhật ký.

IF DB_ID(N'SmartShop') IS NULL
BEGIN
    CREATE DATABASE SmartShop;
END;
GO

USE SmartShop;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL CREATE TABLE dbo.Roles (
    RoleId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    RoleName VARCHAR(30) NOT NULL CONSTRAINT UQ_Roles_RoleName UNIQUE,
    DisplayName NVARCHAR(50) NOT NULL
);
GO
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL CREATE TABLE dbo.Customers (
    CustomerId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    CustomerCode VARCHAR(20) NOT NULL CONSTRAINT UQ_Customers_CustomerCode UNIQUE,
    FullName NVARCHAR(120) NOT NULL,
    Email NVARCHAR(254) NOT NULL CONSTRAINT UQ_Customers_Email UNIQUE,
    Phone VARCHAR(20) NOT NULL,
    Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Customers_Status DEFAULT N'Hoạt động',
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT SYSUTCDATETIME(),
    ProfileVersion ROWVERSION NOT NULL,
    CONSTRAINT CK_Customers_Status CHECK (Status IN (N'Hoạt động', N'Đang khóa'))
);
GO
IF COL_LENGTH(N'dbo.Customers', N'ProfileVersion') IS NULL
    ALTER TABLE dbo.Customers ADD ProfileVersion ROWVERSION NOT NULL;
GO
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL CREATE TABLE dbo.Categories (
    CategoryId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    CategoryName NVARCHAR(100) NOT NULL CONSTRAINT UQ_Categories_CategoryName UNIQUE,
    Description NVARCHAR(300) NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT 1
);
GO
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL CREATE TABLE dbo.Suppliers (
    SupplierId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
    SupplierCode VARCHAR(20) NOT NULL CONSTRAINT UQ_Suppliers_SupplierCode UNIQUE,
    SupplierName NVARCHAR(160) NOT NULL,
    Email NVARCHAR(254) NULL,
    Phone VARCHAR(20) NULL,
    Address NVARCHAR(250) NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_Suppliers_IsActive DEFAULT 1
);
GO
IF OBJECT_ID(N'dbo.Addresses', N'U') IS NULL CREATE TABLE dbo.Addresses (
    AddressId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Addresses PRIMARY KEY,
    CustomerId INT NOT NULL,
    RecipientName NVARCHAR(120) NOT NULL,
    Phone VARCHAR(20) NOT NULL,
    AddressLine NVARCHAR(250) NOT NULL,
    Ward NVARCHAR(100) NULL,
    District NVARCHAR(100) NOT NULL,
    City NVARCHAR(100) NOT NULL,
    IsDefault BIT NOT NULL CONSTRAINT DF_Addresses_IsDefault DEFAULT 0,
    IsActive BIT NOT NULL CONSTRAINT DF_Addresses_IsActive DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Addresses_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Addresses_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId)
);
GO
IF COL_LENGTH(N'dbo.Addresses', N'IsActive') IS NULL
    ALTER TABLE dbo.Addresses ADD IsActive BIT NOT NULL CONSTRAINT DF_Addresses_IsActive DEFAULT 1 WITH VALUES;
GO
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL CREATE TABLE dbo.Products (
    ProductId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    ProductCode CHAR(8) NOT NULL CONSTRAINT UQ_Products_ProductCode UNIQUE,
    CategoryId INT NOT NULL,
    ProductName NVARCHAR(160) NOT NULL,
    Description NVARCHAR(1000) NULL,
    ListPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_ListPrice DEFAULT 0,
    SalePrice DECIMAL(18,2) NOT NULL,
    CostPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_CostPrice DEFAULT 0,
    StockQuantity INT NOT NULL CONSTRAINT DF_Products_StockQuantity DEFAULT 0,
    ImageUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Products_UpdatedAt DEFAULT SYSUTCDATETIME(),
    StockVersion ROWVERSION NOT NULL,
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories(CategoryId),
    CONSTRAINT CK_Products_SalePrice CHECK (SalePrice >= 0),
    CONSTRAINT CK_Products_CostPrice CHECK (CostPrice >= 0),
    CONSTRAINT CK_Products_StockQuantity CHECK (StockQuantity >= 0)
);
GO
IF COL_LENGTH(N'dbo.Products', N'ListPrice') IS NULL EXEC(N'ALTER TABLE dbo.Products ADD ListPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_ListPrice DEFAULT(0) WITH VALUES');
EXEC(N'UPDATE dbo.Products SET ListPrice=SalePrice WHERE ListPrice=0 AND SalePrice>0');
GO
IF COL_LENGTH(N'dbo.Products', N'StockVersion') IS NULL
    ALTER TABLE dbo.Products ADD StockVersion ROWVERSION NOT NULL;
GO
IF OBJECT_ID(N'dbo.ProductCodeSequence', N'SO') IS NULL
    CREATE SEQUENCE dbo.ProductCodeSequence AS INT START WITH 31 INCREMENT BY 1 MINVALUE 1 MAXVALUE 999999 NO CYCLE;
GO
IF OBJECT_ID(N'dbo.CustomerCartItems', N'U') IS NULL CREATE TABLE dbo.CustomerCartItems (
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
GO
IF OBJECT_ID(N'dbo.UserAccounts', N'U') IS NULL CREATE TABLE dbo.UserAccounts (
    UserAccountId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserAccounts PRIMARY KEY,
    RoleId INT NOT NULL,
    CustomerId INT NULL,
    Email NVARCHAR(254) NOT NULL CONSTRAINT UQ_UserAccounts_Email UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,
    IsActive BIT NOT NULL CONSTRAINT DF_UserAccounts_IsActive DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_UserAccounts_CreatedAt DEFAULT SYSUTCDATETIME(),
    LastLoginAt DATETIME2(0) NULL,
    CONSTRAINT FK_UserAccounts_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId),
    CONSTRAINT FK_UserAccounts_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId)
);
GO
IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL CREATE TABLE dbo.Orders (
    OrderId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    OrderCode VARCHAR(20) NOT NULL CONSTRAINT UQ_Orders_OrderCode UNIQUE,
    CustomerId INT NOT NULL,
    AddressId INT NULL,
    Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT N'Chờ duyệt',
    PaymentMethod NVARCHAR(30) NOT NULL,
    PaymentStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_PaymentStatus DEFAULT N'Chưa thu',
    BankTransactionCode VARCHAR(80) NULL,
    StockReservedAt DATETIME2(0) NULL,
    StockReturnedAt DATETIME2(0) NULL,
    CancellationRequestedAt DATETIME2(0) NULL,
    RefundReference VARCHAR(80) NULL,
    VoucherId INT NULL,
    VoucherCode NVARCHAR(50) NULL,
    DiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT 0,
    OrderDate DATETIME2(0) NOT NULL CONSTRAINT DF_Orders_OrderDate DEFAULT SYSUTCDATETIME(),
    Note NVARCHAR(500) NULL,
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId),
    CONSTRAINT FK_Orders_Addresses FOREIGN KEY (AddressId) REFERENCES dbo.Addresses(AddressId),
    CONSTRAINT CK_Orders_Status CHECK (Status IN (N'Chờ duyệt', N'Đã duyệt', N'Đang giao', N'Hoàn thành', N'Đã hủy', N'Giao thất bại')),
    CONSTRAINT CK_Orders_PaymentStatus CHECK (PaymentStatus IN (N'Chưa thu', N'Đã thu')),
    CONSTRAINT CK_Orders_PaymentMethod CHECK (PaymentMethod IN (N'COD', N'Chuyển khoản'))
);
GO
IF COL_LENGTH(N'dbo.Orders', N'PaymentStatus') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD PaymentStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_PaymentStatus DEFAULT N''Chưa thu'' WITH VALUES');
IF COL_LENGTH(N'dbo.Orders', N'BankTransactionCode') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD BankTransactionCode VARCHAR(80) NULL');
IF COL_LENGTH(N'dbo.Orders', N'StockReservedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD StockReservedAt DATETIME2(0) NULL');
IF COL_LENGTH(N'dbo.Orders', N'StockReturnedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD StockReturnedAt DATETIME2(0) NULL');
IF COL_LENGTH(N'dbo.Orders', N'CancellationRequestedAt') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD CancellationRequestedAt DATETIME2(0) NULL');
IF COL_LENGTH(N'dbo.Orders', N'RefundReference') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD RefundReference VARCHAR(80) NULL');
IF COL_LENGTH(N'dbo.Orders', N'VoucherId') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD VoucherId INT NULL');
IF COL_LENGTH(N'dbo.Orders', N'VoucherCode') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD VoucherCode NVARCHAR(50) NULL');
IF COL_LENGTH(N'dbo.Orders', N'DiscountAmount') IS NULL EXEC(N'ALTER TABLE dbo.Orders ADD DiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT 0 WITH VALUES');
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name=N'CK_Orders_Status' AND parent_object_id=OBJECT_ID(N'dbo.Orders')) EXEC(N'ALTER TABLE dbo.Orders DROP CONSTRAINT CK_Orders_Status');
EXEC(N'ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Status CHECK (Status IN (N''Chờ duyệt'', N''Đã duyệt'', N''Đang giao'', N''Hoàn thành'', N''Đã hủy'', N''Giao thất bại''))');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name=N'CK_Orders_PaymentStatus' AND parent_object_id=OBJECT_ID(N'dbo.Orders'))
    EXEC(N'ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_PaymentStatus CHECK (PaymentStatus IN (N''Chưa thu'', N''Đã thu''))');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'UX_Orders_BankTransactionCode' AND object_id=OBJECT_ID(N'dbo.Orders'))
    CREATE UNIQUE INDEX UX_Orders_BankTransactionCode ON dbo.Orders(BankTransactionCode) WHERE BankTransactionCode IS NOT NULL;
GO
IF OBJECT_ID(N'dbo.CheckoutRequests', N'U') IS NULL CREATE TABLE dbo.CheckoutRequests (
    CheckoutRequestId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CheckoutRequests PRIMARY KEY,
    UserAccountId INT NOT NULL,
    RequestKey UNIQUEIDENTIFIER NOT NULL,
    OrderId INT NOT NULL,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_CheckoutRequests_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_CheckoutRequests_User_Request UNIQUE(UserAccountId, RequestKey),
    CONSTRAINT FK_CheckoutRequests_UserAccounts FOREIGN KEY(UserAccountId) REFERENCES dbo.UserAccounts(UserAccountId),
    CONSTRAINT FK_CheckoutRequests_Orders FOREIGN KEY(OrderId) REFERENCES dbo.Orders(OrderId)
);
GO
IF OBJECT_ID(N'dbo.Vouchers', N'U') IS NULL CREATE TABLE dbo.Vouchers (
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
GO
IF OBJECT_ID(N'dbo.VoucherRedemptions', N'U') IS NULL CREATE TABLE dbo.VoucherRedemptions (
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
GO
IF NOT EXISTS(SELECT 1 FROM dbo.Vouchers WHERE VoucherCode=N'SMARTSHOP100')
    INSERT dbo.Vouchers(VoucherCode,DiscountAmount,MinimumOrderAmount,MaximumRedemptions,UsesPerCustomer,StartsAt,EndsAt)
    VALUES(N'SMARTSHOP100',100000,500000,1000,1,'20260101','20271231');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_Orders_Vouchers')
    ALTER TABLE dbo.Orders ADD CONSTRAINT FK_Orders_Vouchers FOREIGN KEY(VoucherId) REFERENCES dbo.Vouchers(VoucherId);
GO
IF OBJECT_ID(N'dbo.OrderDetails', N'U') IS NULL CREATE TABLE dbo.OrderDetails (
    OrderDetailId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderDetails PRIMARY KEY,
    OrderId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders(OrderId),
    CONSTRAINT FK_OrderDetails_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(ProductId),
    CONSTRAINT CK_OrderDetails_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_OrderDetails_UnitPrice CHECK (UnitPrice >= 0),
    CONSTRAINT UQ_OrderDetails_Order_Product UNIQUE (OrderId, ProductId)
);
GO
IF OBJECT_ID(N'dbo.Receipts', N'U') IS NULL CREATE TABLE dbo.Receipts (
    ReceiptId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Receipts PRIMARY KEY,
    ReceiptCode VARCHAR(20) NOT NULL CONSTRAINT UQ_Receipts_ReceiptCode UNIQUE,
    RequestKey UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Receipts_RequestKey DEFAULT NEWID(),
    SupplierId INT NOT NULL,
    Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Receipts_Status DEFAULT N'Hoàn thành',
    ReceivedAt DATETIME2(0) NOT NULL,
    Note NVARCHAR(500) NULL,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Receipts_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Receipts_RequestKey UNIQUE (RequestKey),
    CONSTRAINT FK_Receipts_Suppliers FOREIGN KEY (SupplierId) REFERENCES dbo.Suppliers(SupplierId),
    CONSTRAINT CK_Receipts_Status CHECK (Status IN (N'Chờ duyệt', N'Hoàn thành', N'Đã hủy', N'Từ chối'))
);
GO
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name=N'CK_Receipts_Status' AND parent_object_id=OBJECT_ID(N'dbo.Receipts')) EXEC(N'ALTER TABLE dbo.Receipts DROP CONSTRAINT CK_Receipts_Status');
EXEC(N'ALTER TABLE dbo.Receipts ADD CONSTRAINT CK_Receipts_Status CHECK (Status IN (N''Chờ duyệt'', N''Hoàn thành'', N''Đã hủy'', N''Từ chối''))');
GO
IF OBJECT_ID(N'dbo.AdminAuditLogs', N'U') IS NULL CREATE TABLE dbo.AdminAuditLogs (
    AdminAuditLogId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AdminAuditLogs PRIMARY KEY,
    OccurredAt DATETIME2(0) NOT NULL CONSTRAINT DF_AdminAuditLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
    Actor NVARCHAR(120) NOT NULL,
    EntityType NVARCHAR(40) NOT NULL,
    EntityCode NVARCHAR(40) NOT NULL,
    Action NVARCHAR(80) NOT NULL,
    FromState NVARCHAR(100) NOT NULL,
    ToState NVARCHAR(100) NOT NULL,
    Details NVARCHAR(500) NULL
);
GO
IF OBJECT_ID(N'dbo.ReceiptDetails', N'U') IS NULL CREATE TABLE dbo.ReceiptDetails (
    ReceiptDetailId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReceiptDetails PRIMARY KEY,
    ReceiptId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    UnitCost DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_ReceiptDetails_Receipts FOREIGN KEY (ReceiptId) REFERENCES dbo.Receipts(ReceiptId),
    CONSTRAINT FK_ReceiptDetails_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(ProductId),
    CONSTRAINT CK_ReceiptDetails_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_ReceiptDetails_UnitCost CHECK (UnitCost >= 0),
    CONSTRAINT UQ_ReceiptDetails_Receipt_Product UNIQUE (ReceiptId, ProductId)
);
GO
IF OBJECT_ID(N'dbo.StockAdjustments', N'U') IS NULL CREATE TABLE dbo.StockAdjustments (
    StockAdjustmentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockAdjustments PRIMARY KEY,
    ProductId INT NOT NULL,
    RequestKey UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_StockAdjustments_RequestKey DEFAULT NEWID(),
    ExpectedStockVersion BINARY(8) NULL,
    StockBefore INT NOT NULL,
    CountedQuantity INT NOT NULL,
    QuantityChange INT NOT NULL,
    Reason NVARCHAR(300) NOT NULL,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_StockAdjustments_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_StockAdjustments_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(ProductId),
    CONSTRAINT CK_StockAdjustments_QuantityChange CHECK (QuantityChange <> 0),
    CONSTRAINT CK_StockAdjustments_Count CHECK (StockBefore >= 0 AND CountedQuantity >= 0 AND QuantityChange = CountedQuantity - StockBefore),
    CONSTRAINT UQ_StockAdjustments_RequestKey UNIQUE (RequestKey)
);
GO
IF COL_LENGTH(N'dbo.StockAdjustments', N'StockBefore') IS NULL
    ALTER TABLE dbo.StockAdjustments ADD StockBefore INT NULL, CountedQuantity INT NULL;
GO
IF COL_LENGTH(N'dbo.StockAdjustments', N'RequestKey') IS NULL
    ALTER TABLE dbo.StockAdjustments ADD RequestKey UNIQUEIDENTIFIER NULL;
GO
IF COL_LENGTH(N'dbo.StockAdjustments', N'ExpectedStockVersion') IS NULL
    ALTER TABLE dbo.StockAdjustments ADD ExpectedStockVersion BINARY(8) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_StockAdjustments_RequestKey' AND object_id = OBJECT_ID(N'dbo.StockAdjustments'))
    CREATE UNIQUE INDEX UQ_StockAdjustments_RequestKey ON dbo.StockAdjustments(RequestKey) WHERE RequestKey IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StockAdjustments_Count' AND parent_object_id = OBJECT_ID(N'dbo.StockAdjustments'))
    ALTER TABLE dbo.StockAdjustments ADD CONSTRAINT CK_StockAdjustments_Count CHECK ((StockBefore IS NULL OR StockBefore >= 0) AND (CountedQuantity IS NULL OR CountedQuantity >= 0) AND (StockBefore IS NULL OR CountedQuantity IS NULL OR QuantityChange = CountedQuantity - StockBefore));
GO
IF OBJECT_ID(N'dbo.InventoryMovements', N'U') IS NULL CREATE TABLE dbo.InventoryMovements (
    InventoryMovementId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InventoryMovements PRIMARY KEY,
    ProductId INT NOT NULL,
    ReceiptDetailId INT NULL,
    StockAdjustmentId INT NULL,
    OrderDetailId INT NULL,
    MovementType VARCHAR(20) NOT NULL,
    QuantityChange INT NOT NULL,
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_InventoryMovements_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_InventoryMovements_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(ProductId),
    CONSTRAINT FK_InventoryMovements_ReceiptDetails FOREIGN KEY (ReceiptDetailId) REFERENCES dbo.ReceiptDetails(ReceiptDetailId),
    CONSTRAINT FK_InventoryMovements_StockAdjustments FOREIGN KEY (StockAdjustmentId) REFERENCES dbo.StockAdjustments(StockAdjustmentId),
    CONSTRAINT FK_InventoryMovements_OrderDetails FOREIGN KEY (OrderDetailId) REFERENCES dbo.OrderDetails(OrderDetailId),
    CONSTRAINT CK_InventoryMovements_Source CHECK ((ReceiptDetailId IS NOT NULL AND StockAdjustmentId IS NULL AND OrderDetailId IS NULL) OR (ReceiptDetailId IS NULL AND StockAdjustmentId IS NOT NULL AND OrderDetailId IS NULL) OR (ReceiptDetailId IS NULL AND StockAdjustmentId IS NULL AND OrderDetailId IS NOT NULL)),
    CONSTRAINT CK_InventoryMovements_Type CHECK (MovementType IN ('NHAP', 'XUAT', 'DIEU_CHINH', 'NHAN_LAI')),
    CONSTRAINT CK_InventoryMovements_Quantity CHECK (QuantityChange <> 0)
);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Roles)
    INSERT dbo.Roles (RoleName, DisplayName) VALUES ('Admin', N'Quản trị'), ('Customer', N'Khách hàng');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
    INSERT dbo.Categories (CategoryName) VALUES (N'Âm thanh'), (N'Điện thoại'), (N'Laptop'), (N'Phụ kiện'), (N'Tablet'), (N'Lưu trữ');
IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers)
    INSERT dbo.Suppliers (SupplierCode, SupplierName, Email, Phone, Address) VALUES
    ('NCC001', N'Công ty TNHH DigiWorld', 'contact@digiworld.example', '02838123456', N'TP. Hồ Chí Minh'),
    ('NCC002', N'FPT Synnex Việt Nam', 'sales@fptsynnex.example', '02838234567', N'TP. Hồ Chí Minh'),
    ('NCC003', N'Công ty Phân phối CMC', 'info@cmcdistribution.example', '02438345678', N'Hà Nội'),
    ('NCC004', N'An Phát Computer', 'kinhdoanh@anphat.example', '02438456789', N'Hà Nội'),
    ('NCC005', N'SmartCom Việt Nam', 'sales@smartcom.example', '02838567890', N'TP. Hồ Chí Minh');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Customers)
INSERT dbo.Customers (CustomerCode, FullName, Email, Phone, Status) VALUES
('KH001',N'Nguyễn Minh Anh','minhanh@gmail.com','0912345670',N'Hoạt động'),('KH002',N'Trần Quốc Huy','quochuy@gmail.com','0912345807',N'Hoạt động'),('KH003',N'Lê Ngọc Hà','ngoc.ha@gmail.com','0912345944',N'Hoạt động'),('KH004',N'Phạm Gia Bảo','giabao@gmail.com','0912346081',N'Đang khóa'),('KH005',N'Hoàng Thùy Linh','minhanh5@gmail.com','0912346218',N'Hoạt động'),
('KH006',N'Võ Thành Đạt','quochuy6@gmail.com','0912346355',N'Hoạt động'),('KH007',N'Đặng Khánh Vy','ngoc.ha7@gmail.com','0912346492',N'Hoạt động'),('KH008',N'Bùi Đức Minh','giabao8@gmail.com','0912346629',N'Hoạt động'),('KH009',N'Phan Ngọc Mai','minhanh9@gmail.com','0912346766',N'Hoạt động'),('KH010',N'Đỗ Gia Hân','quochuy10@gmail.com','0912346903',N'Hoạt động'),
('KH011',N'Ngô Tuấn Kiệt','ngoc.ha11@gmail.com','0912347040',N'Hoạt động'),('KH012',N'Dương Bảo Trân','giabao12@gmail.com','0912347177',N'Hoạt động'),('KH013',N'Lý Minh Khang','minhanh13@gmail.com','0912347314',N'Hoạt động'),('KH014',N'Huỳnh Yến Nhi','quochuy14@gmail.com','0912347451',N'Hoạt động'),('KH015',N'Trương Quốc Bảo','ngoc.ha15@gmail.com','0912347588',N'Hoạt động'),
('KH016',N'Mai Phương Thảo','giabao16@gmail.com','0912347725',N'Hoạt động'),('KH017',N'Đinh Anh Tú','minhanh17@gmail.com','0912347862',N'Hoạt động'),('KH018',N'Vũ Hoàng Nam','quochuy18@gmail.com','0912347999',N'Đang khóa'),('KH019',N'Cao Mỹ Duyên','ngoc.ha19@gmail.com','0912348136',N'Hoạt động'),('KH020',N'Hồ Nhật Minh','giabao20@gmail.com','0912348273',N'Hoạt động'),
('KH021',N'Tạ Thanh Tâm','minhanh21@gmail.com','0912348410',N'Hoạt động'),('KH022',N'Lâm Gia Phúc','quochuy22@gmail.com','0912348547',N'Hoạt động'),('KH023',N'Châu Bảo Ngọc','ngoc.ha23@gmail.com','0912348684',N'Hoạt động'),('KH024',N'Đoàn Minh Quân','giabao24@gmail.com','0912348821',N'Hoạt động'),('KH025',N'Tôn Như Ý','minhanh25@gmail.com','0912348958',N'Hoạt động'),
('KH026',N'Phùng Hải Đăng','quochuy26@gmail.com','0912349095',N'Hoạt động'),('KH027',N'Lương Thảo My','ngoc.ha27@gmail.com','0912349232',N'Hoạt động'),('KH028',N'Triệu Minh Đức','giabao28@gmail.com','0912349369',N'Hoạt động'),('KH029',N'Vương Khánh An','minhanh29@gmail.com','0912349506',N'Hoạt động'),('KH030',N'La Hoài Phương','quochuy30@gmail.com','0912349643',N'Hoạt động');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Addresses)
INSERT dbo.Addresses (CustomerId, RecipientName, Phone, AddressLine, Ward, District, City, IsDefault)
SELECT CustomerId, FullName, Phone, N'12 Nguyễn Văn Bảo', N'Phường 4', N'Gò Vấp', N'TP. Hồ Chí Minh', 1
FROM dbo.Customers WHERE CustomerCode = 'KH001';
GO

/* Seed one address for each of the 30 demo customers. */
INSERT dbo.Addresses (CustomerId, RecipientName, Phone, AddressLine, Ward, District, City, IsDefault)
SELECT c.CustomerId, c.FullName, c.Phone,
       CONCAT((c.CustomerId % 200) + 1, N' Nguyễn Văn Bảo'),
       CASE c.CustomerId % 4 WHEN 0 THEN N'Phường 4' WHEN 1 THEN N'Phường 5' WHEN 2 THEN N'Phường 6' ELSE N'Phường 7' END,
       CASE c.CustomerId % 3 WHEN 0 THEN N'Gò Vấp' WHEN 1 THEN N'Bình Thạnh' ELSE N'Tân Bình' END,
       N'TP. Hồ Chí Minh', 1
FROM dbo.Customers c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Addresses a WHERE a.CustomerId = c.CustomerId);
GO

/* Thirty demo accounts: one Admin and 29 Customer accounts. The remaining
   customer record can represent a guest checkout. All demo logins use
   Admin123! and an ASP.NET Core Identity V3 PBKDF2 password hash. */
IF NOT EXISTS (SELECT 1 FROM dbo.UserAccounts)
BEGIN
    DECLARE @demoPasswordHash NVARCHAR(500) = N'AQAAAAEAAdTAAAAAEBAhMkNUZXaHmKm6y9zt/g+CoEq6q9OJxykIJtJ3pLrv241K2nrSgsJuD9/Ny0QGiQ==';
    DECLARE @adminRoleId INT = (SELECT RoleId FROM dbo.Roles WHERE RoleName = 'Admin');
    DECLARE @customerRoleId INT = (SELECT RoleId FROM dbo.Roles WHERE RoleName = 'Customer');

    INSERT dbo.UserAccounts (RoleId, CustomerId, Email, PasswordHash, IsActive)
    VALUES (@adminRoleId, NULL, N'admin@smartshop.local', @demoPasswordHash, 1);

    INSERT dbo.UserAccounts (RoleId, CustomerId, Email, PasswordHash, IsActive)
    SELECT TOP (29) @customerRoleId, c.CustomerId, c.Email, @demoPasswordHash, 1
    FROM dbo.Customers c
    ORDER BY c.CustomerId;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products)
INSERT dbo.Products (ProductCode, CategoryId, ProductName, Description, ListPrice, SalePrice, CostPrice, StockQuantity, ImageUrl)
SELECT v.ProductCode, c.CategoryId, v.ProductName, NULL, v.SalePrice, v.SalePrice, v.CostPrice, v.StockQuantity, NULL
FROM (VALUES
('SP001',N'Âm thanh',N'Tai nghe Sony WH-1000XM5',8490000,6112800,18),('SP002',N'Điện thoại',N'Apple iPhone 16',21990000,15832800,12),('SP003',N'Laptop',N'Laptop ASUS Zenbook',28990000,20872800,7),('SP004',N'Phụ kiện',N'Chuột Logitech MX Master 3S',2390000,1720800,32),('SP005',N'Tablet',N'Samsung Galaxy Tab S9',16990000,12232800,9),('SP006',N'Âm thanh',N'Loa JBL Charge 5',3490000,2512800,25),
('SP007',N'Laptop',N'Apple MacBook Air M3',27990000,20152800,11),('SP008',N'Laptop',N'Dell Inspiron 14',18990000,13672800,14),('SP009',N'Laptop',N'Lenovo ThinkPad E14',21900000,15768000,8),('SP010',N'Laptop',N'ASUS Vivobook 15 OLED',16990000,12232800,16),
('SP011',N'Điện thoại',N'iPhone 15 128GB',18990000,13672800,20),('SP012',N'Điện thoại',N'Samsung Galaxy S24',19990000,14392800,13),('SP013',N'Điện thoại',N'Xiaomi Redmi Note 13 Pro',7990000,5752800,28),('SP014',N'Điện thoại',N'OPPO Reno 11F',8990000,6472800,17),
('SP015',N'Tablet',N'iPad Air M2',16990000,12232800,10),('SP016',N'Tablet',N'Samsung Galaxy Tab A9+',6990000,5032800,22),('SP017',N'Tablet',N'Xiaomi Pad 6',8990000,6472800,19),('SP018',N'Tablet',N'Lenovo Tab P12',10990000,7912800,6),
('SP019',N'Âm thanh',N'AirPods Pro 2',5990000,4312800,31),('SP020',N'Âm thanh',N'Sony WH-CH720N',2790000,2008800,24),('SP021',N'Âm thanh',N'Loa Marshall Emberton II',4990000,3592800,15),('SP022',N'Âm thanh',N'Soundbar Samsung HW-B550',5990000,4312800,8),
('SP023',N'Phụ kiện',N'Bàn phím Keychron K2',2190000,1576800,26),('SP024',N'Phụ kiện',N'Chuột Logitech G Pro X',3490000,2512800,18),('SP025',N'Phụ kiện',N'Màn hình LG UltraGear 27',7990000,5752800,12),('SP026',N'Phụ kiện',N'Webcam Logitech C920',1890000,1360800,21),
('SP027',N'Lưu trữ',N'Ổ cứng SSD Samsung T7 1TB',3990000,2872800,30),('SP028',N'Lưu trữ',N'USB Kingston DataTraveler 128GB',490000,352800,45),('SP029',N'Lưu trữ',N'Ổ cứng WD Elements 2TB',2290000,1648800,16),('SP030',N'Lưu trữ',N'Thẻ nhớ SanDisk Extreme 256GB',1290000,928800,33)
) AS v(ProductCode, CategoryName, ProductName, SalePrice, CostPrice, StockQuantity)
JOIN dbo.Categories c ON c.CategoryName = v.CategoryName;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Orders)
BEGIN
    DECLARE @i INT = 1;
    WHILE @i <= 30
    BEGIN
        DECLARE @customerId INT = (SELECT CustomerId FROM dbo.Customers WHERE CustomerCode = 'KH' + RIGHT('000' + CONVERT(VARCHAR(3), @i), 3));
        DECLARE @productId INT = (SELECT ProductId FROM dbo.Products WHERE ProductCode = 'SP' + RIGHT('000' + CONVERT(VARCHAR(3), @i), 3));
        DECLARE @price DECIMAL(18,2) = (SELECT SalePrice FROM dbo.Products WHERE ProductId = @productId);
        DECLARE @orderId INT;
        INSERT dbo.Orders (OrderCode, CustomerId, AddressId, Status, PaymentMethod, OrderDate)
        VALUES ('DH' + CONVERT(VARCHAR(10), 10241 - @i + 1), @customerId,
            CASE WHEN @i = 1 THEN (SELECT TOP (1) AddressId FROM dbo.Addresses WHERE CustomerId = @customerId) ELSE NULL END,
            CASE @i % 5 WHEN 0 THEN N'Đã hủy' WHEN 1 THEN N'Chờ duyệt' WHEN 2 THEN N'Đang giao' ELSE N'Hoàn thành' END,
            CASE WHEN @i % 2 = 0 THEN N'Chuyển khoản' ELSE N'COD' END,
            DATEADD(DAY, -(@i - 1), CONVERT(DATE, '2026-11-29')));
        SET @orderId = SCOPE_IDENTITY();
        INSERT dbo.OrderDetails (OrderId, ProductId, Quantity, UnitPrice)
        VALUES (@orderId, @productId, 1 + (@i % 3), @price);
        SET @i += 1;
    END;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Receipts)
BEGIN
    DECLARE @r INT = 1;
    WHILE @r <= 30
    BEGIN
        DECLARE @receiptProductId INT = (SELECT ProductId FROM dbo.Products WHERE ProductCode = 'SP' + RIGHT('000' + CONVERT(VARCHAR(3), ((@r - 1) * 7 % 30) + 1), 3));
        DECLARE @receiptCost DECIMAL(18,2) = (SELECT CostPrice FROM dbo.Products WHERE ProductId = @receiptProductId);
        DECLARE @supplierId INT = ((@r - 1) % 5) + 1;
        DECLARE @receiptId INT;
        INSERT dbo.Receipts (ReceiptCode, SupplierId, Status, ReceivedAt)
        VALUES ('PN' + CONVERT(VARCHAR(10), 20261130 - @r + 1), @supplierId,
            CASE WHEN @r % 9 = 0 THEN N'Chờ duyệt' ELSE N'Hoàn thành' END,
            DATEADD(DAY, -((@r - 1) % 28), CONVERT(DATE, '2026-11-29')));
        SET @receiptId = SCOPE_IDENTITY();
        INSERT dbo.ReceiptDetails (ReceiptId, ProductId, Quantity, UnitCost)
        VALUES (@receiptId, @receiptProductId, 5 + (@r * 3 % 26), @receiptCost);
        SET @r += 1;
    END;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.StockAdjustments)
BEGIN
    DECLARE @a INT = 1;
    WHILE @a <= 30
    BEGIN
        DECLARE @adjustProductId INT = (SELECT ProductId FROM dbo.Products WHERE ProductCode = 'SP' + RIGHT('000' + CONVERT(VARCHAR(3), ((@a - 1) * 11 % 30) + 1), 3));
        DECLARE @change INT = CASE WHEN @a % 4 = 0 THEN -1 ELSE 2 + (@a % 7) END;
        DECLARE @countedQuantity INT = (SELECT StockQuantity FROM dbo.Products WHERE ProductId = @adjustProductId);
        IF @change > @countedQuantity SET @change = @countedQuantity;
        INSERT dbo.StockAdjustments (ProductId, StockBefore, CountedQuantity, QuantityChange, Reason, CreatedAt)
        VALUES (@adjustProductId, @countedQuantity - @change, @countedQuantity, @change,
            CASE WHEN @change < 0 THEN N'Hàng lỗi / thất thoát sau kiểm kê' ELSE N'Cập nhật lệch số liệu kiểm kê' END,
            DATEADD(DAY, -((@a - 1) % 28), CONVERT(DATE, '2026-11-29')));
        SET @a += 1;
    END;
END;
GO

INSERT dbo.InventoryMovements (ProductId, ReceiptDetailId, MovementType, QuantityChange, CreatedAt)
SELECT detail.ProductId, detail.ReceiptDetailId, 'NHAP', detail.Quantity, receipt.ReceivedAt
FROM dbo.ReceiptDetails detail
JOIN dbo.Receipts receipt ON receipt.ReceiptId = detail.ReceiptId
WHERE receipt.Status = N'Hoàn thành'
  AND NOT EXISTS (SELECT 1 FROM dbo.InventoryMovements movement WHERE movement.ReceiptDetailId = detail.ReceiptDetailId);
INSERT dbo.InventoryMovements (ProductId, StockAdjustmentId, MovementType, QuantityChange, CreatedAt)
SELECT adjustment.ProductId, adjustment.StockAdjustmentId, 'DIEU_CHINH', adjustment.QuantityChange, adjustment.CreatedAt
FROM dbo.StockAdjustments adjustment
WHERE NOT EXISTS (SELECT 1 FROM dbo.InventoryMovements movement WHERE movement.StockAdjustmentId = adjustment.StockAdjustmentId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_Category_Active' AND object_id = OBJECT_ID(N'dbo.Products'))
    CREATE INDEX IX_Products_Category_Active ON dbo.Products(CategoryId, IsActive) INCLUDE (ProductCode, ProductName, SalePrice, StockQuantity);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_Customer_Date' AND object_id = OBJECT_ID(N'dbo.Orders'))
    CREATE INDEX IX_Orders_Customer_Date ON dbo.Orders(CustomerId, OrderDate DESC) INCLUDE (OrderCode, Status, PaymentMethod);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Receipts_Date' AND object_id = OBJECT_ID(N'dbo.Receipts'))
    CREATE INDEX IX_Receipts_Date ON dbo.Receipts(ReceivedAt DESC) INCLUDE (ReceiptCode, SupplierId, Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_UserAccounts_Customer' AND object_id = OBJECT_ID(N'dbo.UserAccounts'))
    CREATE UNIQUE INDEX UX_UserAccounts_Customer ON dbo.UserAccounts(CustomerId) WHERE CustomerId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_InventoryMovements_ReceiptDetail' AND object_id = OBJECT_ID(N'dbo.InventoryMovements'))
    CREATE UNIQUE INDEX UX_InventoryMovements_ReceiptDetail ON dbo.InventoryMovements(ReceiptDetailId) WHERE ReceiptDetailId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_InventoryMovements_StockAdjustment' AND object_id = OBJECT_ID(N'dbo.InventoryMovements'))
    CREATE UNIQUE INDEX UX_InventoryMovements_StockAdjustment ON dbo.InventoryMovements(StockAdjustmentId) WHERE StockAdjustmentId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_InventoryMovements_OrderDetail' AND object_id = OBJECT_ID(N'dbo.InventoryMovements'))
    CREATE UNIQUE INDEX UX_InventoryMovements_OrderDetail ON dbo.InventoryMovements(OrderDetailId) WHERE OrderDetailId IS NOT NULL;
GO

/* Quick count of all tables. Roles/categories/suppliers are fixed reference data;
   transaction ledger rows are derived from completed receipts and adjustments. */
SELECT N'Roles' AS Entity, COUNT_BIG(*) AS RecordCount FROM dbo.Roles
UNION ALL SELECT N'Customers', COUNT_BIG(*) FROM dbo.Customers
UNION ALL SELECT N'Categories', COUNT_BIG(*) FROM dbo.Categories
UNION ALL SELECT N'Suppliers', COUNT_BIG(*) FROM dbo.Suppliers
UNION ALL SELECT N'Addresses', COUNT_BIG(*) FROM dbo.Addresses
UNION ALL SELECT N'Products', COUNT_BIG(*) FROM dbo.Products
UNION ALL SELECT N'CustomerCartItems', COUNT_BIG(*) FROM dbo.CustomerCartItems
UNION ALL SELECT N'UserAccounts', COUNT_BIG(*) FROM dbo.UserAccounts
UNION ALL SELECT N'Orders', COUNT_BIG(*) FROM dbo.Orders
UNION ALL SELECT N'OrderDetails', COUNT_BIG(*) FROM dbo.OrderDetails
UNION ALL SELECT N'Receipts', COUNT_BIG(*) FROM dbo.Receipts
UNION ALL SELECT N'ReceiptDetails', COUNT_BIG(*) FROM dbo.ReceiptDetails
UNION ALL SELECT N'StockAdjustments', COUNT_BIG(*) FROM dbo.StockAdjustments
UNION ALL SELECT N'InventoryMovements', COUNT_BIG(*) FROM dbo.InventoryMovements;
GO
