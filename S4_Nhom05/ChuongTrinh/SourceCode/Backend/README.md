# SmartShop - lớp dữ liệu C#

Backend hiện chỉ là lớp kết nối SQL Server và truy cập dữ liệu. Không có ASP.NET Core, REST API, endpoint HTTP, JWT, CORS hoặc xử lý request từ trình duyệt. Giao diện React tiếp tục chạy bằng dữ liệu demo và chưa kết nối backend.

## Cấu trúc theo chức năng trong báo cáo

```text
Backend/
├── SmartShop.Database/                  Thư viện kết nối và truy cập SQL Server
│   ├── Entities/DiagramEntities.cs       19 lớp dữ liệu theo Class Diagram/RDM
│   ├── Persistence/SqlConnectionFactory  Tạo và kiểm tra kết nối
│   └── Repositories/
│       ├── User/                         Danh mục, giỏ hàng, đơn hàng
│       └── Admin/                        Sản phẩm, khách hàng, đơn, kho, báo cáo
├── SmartShop.Database.Check/             Chương trình console kiểm tra kết nối
└── SmartShop.Backend.sln
```

Các repository dùng tham số SQL, mở kết nối theo từng thao tác và dùng giao dịch SQL khi cập nhật đồng thời nhiều bảng. Mã sản phẩm, phiếu nhập, trạng thái đơn, thanh toán, tồn kho và các truy vấn báo cáo dùng tên quan hệ trong RDM của báo cáo.

## Tạo cơ sở dữ liệu

Trong SSMS, chạy lần lượt `S4_Nhom05/ChuongTrinh/Database/S4_Nhom05_DB.sql` rồi `S4_Nhom05/ChuongTrinh/Database/SmartShop_Diagram_DB.sql` từ thư mục gốc dự án. Script thứ hai bổ sung 19 quan hệ theo báo cáo vào database `SmartShop`, giữ nguyên các bảng tiếng Anh và dữ liệu hiện có, rồi sao chép danh mục/sản phẩm, khách hàng, đơn và phiếu nhập sang các bảng RDM. Các đơn cũ được nhập ở trạng thái `Chưa thu`, vì cơ sở dữ liệu trước đó không lưu thông tin xác nhận thu tiền. Có thể chạy lại để bổ sung quan hệ hoặc dữ liệu còn thiếu.

## Cấu hình kết nối và kiểm tra

Mở PowerShell ở thư mục `Backend`:

```powershell
$env:SMARTSHOP_CONNECTION_STRING = "Server=localhost;Database=SmartShop;Trusted_Connection=True;Encrypt=Optional;TrustServerCertificate=True;"
dotnet build .\SmartShop.Backend.sln
dotnet run --project .\SmartShop.Database.Check
```

Nếu dùng SQL Server Express, thay `Server=localhost` bằng tên instance, ví dụ `Server=localhost\SQLEXPRESS`. Dùng `SQL Server Authentication` thì thay `Trusted_Connection=True` bằng `User ID=...;Password=...;`. Không ghi thông tin kết nối thật vào Git.

Lớp kết nối có thể được dùng từ một chương trình C# khác:

```csharp
var sql = SqlConnectionFactory.FromEnvironment();
await using var connection = await sql.OpenAsync();
```

## Ranh giới hiện tại

React chạy trong trình duyệt nên không thể kết nối an toàn trực tiếp tới SQL Server. Hiện frontend được giữ ở trạng thái demo/chưa backend như yêu cầu. Khi cần nối React với dữ liệu thật, sẽ cần thêm một lớp máy chủ trung gian; không nên đưa chuỗi kết nối database xuống trình duyệt.

Mô hình lớp trong báo cáo có 19 quan hệ. Một số luồng nghiệp vụ đề cập tài khoản/phiên, trạng thái khóa khách hàng, nhật ký biến động kho, mã chống gửi lặp, lịch sử kiểm kê và hoàn lượt voucher khi hủy; RDM chưa có quan hệ/cột cần thiết để lưu các dữ liệu này. RDM cũng chưa có tên loại sản phẩm và liên kết voucher đã dùng từ đơn hàng. Bản này không tự thêm bảng ngoài sơ đồ; cần cập nhật sơ đồ trước khi hiện thực đầy đủ các luồng đó.
