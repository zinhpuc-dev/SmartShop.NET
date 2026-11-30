# Cơ sở dữ liệu

Thư mục này dành cho cấu trúc dữ liệu dùng chung của SmartShop.NET.

- `scripts/`: script khởi tạo, cập nhật và dữ liệu mẫu.
- `diagrams/`: sơ đồ cơ sở dữ liệu.

Các nhánh môn học dùng cùng nền dữ liệu trừ khi yêu cầu môn học có quy định khác. Khi đổi tên bảng hoặc cột, cập nhật script và sơ đồ liên quan trong cùng thay đổi.

## MySQL của nhánh CSharp

Database `quan_ly_cua_hang_dien_tu` chạy tại `127.0.0.1:3306`.

- `QuanLyCuaHangDienTu_MySQL.sql` tạo 19 bảng và dữ liệu mẫu. Script có `DROP TABLE`; chỉ dùng khi khởi tạo database mới hoặc khi chủ động muốn dựng lại toàn bộ dữ liệu.
- `migrations/2026-11-category-name.sql` bổ sung tên danh mục cho database đã có. Chạy một lần sau schema gốc; migration không xóa bảng hay bản ghi.
- `LOAI_SAN_PHAM.TenLoai` là nhãn hiển thị cho khách hàng và quản trị viên; `MaLoai` tiếp tục là mã nội bộ dùng liên kết sản phẩm.
- Chuỗi kết nối lưu trong User Secrets của `GUI/user/SmartShop.User.csproj` hoặc biến môi trường `SMARTSHOP_DB_CONNECTION`; không commit thông tin đăng nhập.
- Đăng nhập quản trị giữ cấu hình cục bộ trong User Secrets. Khách hàng hiện dùng luồng mua hàng khách; đăng nhập tài khoản thành viên chưa tích hợp.


## Voucher hunt

`migrations/2026-11-voucher-hunt.sql` adds the isolated voucher-hunt play log. Apply it after the base schema to enable `/voucher-hunt` on an existing database.
