# SmartShop Razor MVC

Ứng dụng Razor MVC chia ba lớp:

- **Web**: MVC controllers, Razor views, đăng nhập và phân quyền.
- **Business**: model, contract, đăng nhập/đăng ký, catalog và nghiệp vụ tra cứu.
- **Data**: repository dùng Microsoft.Data.SqlClient để đọc/ghi SQL Server.

## Kết nối SQL Server

Connection string mặc định ở `appsettings.json` dùng Windows Authentication tới `.SQLEXPRESS`, database `SmartShop`. Chạy seed trước theo hướng dẫn trong `../Database/README.md`. Nếu dùng server khác, đặt biến môi trường `ConnectionStrings__SmartShop` để ghi đè; không ghi mật khẩu thật vào source control.

Các repository hiện kết nối dữ liệu đăng nhập/đăng ký, catalog sản phẩm, danh sách Admin (khách hàng, đơn hàng, phiếu nhập, điều chỉnh tồn), tồn kho và báo cáo doanh thu/chi phí/chênh lệch.

## Hai luồng tài khoản

- **Khách hàng:** `/Account/Login`, đăng ký tại `/Account/Register`. Customer mới vào giỏ hàng và đơn hàng.
- **Admin:** `/Admin/Login`; các trang `/Admin/*` yêu cầu role Admin. Đăng nhập sai cổng sẽ không chuyển vai trò.
- Seed tạo một Admin và 29 tài khoản Customer. Tài khoản demo dùng mật khẩu `Admin123!`.

## Chạy web

Từ thư mục `SourceCode`:

```powershell
dotnet run --project .\SmartShop.Web.csproj
```

Mở `http://localhost:5200`.

## Phạm vi kết nối

Đọc và đăng ký tài khoản, catalog, giỏ hàng, địa chỉ giao hàng, tạo đơn và lịch sử đơn khách hàng dùng SQL Server. Đặt hàng giữ tồn kho trong cùng giao dịch; hủy đơn chờ duyệt hoàn tồn kho. Admin tiếp tục duyệt và cập nhật trạng thái đơn trong database. Khôi phục mật khẩu qua email chưa được cấu hình.
