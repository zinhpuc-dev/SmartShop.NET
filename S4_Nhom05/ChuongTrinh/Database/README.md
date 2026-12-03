# SmartShop SQL Server demo database

## Create and seed

Run from PowerShell with SQL Server Express and Windows Authentication:

```powershell
sqlcmd -S .\SQLEXPRESS -E -C -b -i .\S4_Nhom05\ChuongTrinh\Database\S4_Nhom05_DB.sql
```

The script creates `SmartShop` if it does not exist, creates the tables, inserts demo data and prints a row count for every table. It does not drop existing data.

To start the Razor site after seeding, run from `S4_Nhom05/ChuongTrinh/SourceCode`:

```powershell
dotnet run --project .\SmartShop.Web.csproj
```

The default connection string in `SourceCode/appsettings.json` uses Windows Authentication with the local `SQLEXPRESS` instance. Override it with `ConnectionStrings__SmartShop` if your server or authentication mode differs.

## Seed size

The operational tables have 30 demo rows: Customers, Addresses, Products, UserAccounts, Orders, OrderDetails, Receipts, ReceiptDetails and StockAdjustments. CustomerCartItems starts empty and stores each signed-in customer's cart. Lookup tables retain the report-aligned values: two roles (Admin and Customer), six product categories and five suppliers. InventoryMovements is an audit ledger, so its count is derived from receipts, orders and stock adjustments.

The UserAccounts seed contains one Admin and 29 Customer accounts. All demo accounts use the development-only password `Admin123!`; hashes are stored in ASP.NET Core Identity V3 PBKDF2 format. The thirtieth customer record can be used as a guest customer in sample orders. Never use these demo credentials in production.
