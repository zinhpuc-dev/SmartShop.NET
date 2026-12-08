# SmartShop — nhánh CSharp

Ứng dụng .NET 10 Blazor, tổ chức GUI–BUS–DAO–DTO và dùng MySQL. Giao diện khách hàng và quản trị có layout, điều hướng và lối vào riêng; quản trị viên đăng nhập tại `/admin/login`, khách hàng bắt đầu tại `/`.

## Chạy ứng dụng

Mã nguồn và solution nằm trong `SourceCode/`, báo cáo trong `BaoCao/`, hình ảnh trong `HinhAnh/`. Yêu cầu .NET 10 SDK và MySQL đang chạy. Cấu hình `ConnectionStrings:SmartShop` trong User Secrets của `SourceCode/GUI/user/SmartShop.User.csproj`, sau đó chạy từ thư mục gốc:

```powershell
dotnet run --project SourceCode/GUI/user/SmartShop.User.csproj --launch-profile http
```

Mở `http://localhost:5264`. Tài khoản quản trị cục bộ được cấu hình riêng trong User Secrets; ứng dụng không lưu mật khẩu quản trị dạng rõ trong mã nguồn.

## Cơ sở dữ liệu

- Database: `quan_ly_cua_hang_dien_tu` trên `127.0.0.1:3306`.
- Tạo database mới bằng `SourceCode/Database/QuanLyCuaHangDienTu_MySQL.sql`.
- Với database đã có, chạy migration `SourceCode/Database/migrations/2026-11-category-name.sql` một lần để bổ sung tên danh mục mà không xóa dữ liệu.
- Không chạy lại script khởi tạo trên database đang dùng; script có `DROP TABLE` và nạp dữ liệu mẫu.

Kết nối dùng User Secrets hoặc biến môi trường `SMARTSHOP_DB_CONNECTION`; không đưa thông tin đăng nhập vào Git.
