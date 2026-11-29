# SmartShop Admin — triển khai và kiểm chứng

Cập nhật **30/11/2026**. Tình trạng hiện tại được ghi đầu tài liệu; phần sau là lịch sử ngày 08/11.

## Cập nhật hiện tại — 30/11/2026

User hiện dùng MySQL `CuaHangMySqlDAO`: checkout ghi đơn/chi tiết transactionally, giữ số lượng còn bán cho các đơn chờ xử lý, và cho hủy trước xuất giao. Admin xuất giao mới trừ `TON_KHO`; giao thất bại chỉ được cộng tồn khi xác nhận hàng hoàn đã về. Nhập hàng vẫn cộng tồn cùng transaction.

Báo cáo dùng đơn hoàn thành để tính doanh thu/sản phẩm bán theo ngày lập đơn và phiếu nhập để tính chi phí nhập theo ngày nhập. Truy vấn báo cáo nằm trong `ThongKeDAO`, kiểm tra kỳ và điều phối nằm trong `ThongKeBUS`; GUI gọi dịch vụ thống kê riêng, còn `DonHangDAO/DonHangBUS` chỉ xử lý đơn hàng. “Chênh lệch thu–nhập” không phải lợi nhuận ròng. Build solution thành công với 0 cảnh báo/0 lỗi; smoke suite hiện có qua toàn bộ kiểm tra. Suite được xóa sau khi chạy theo yêu cầu dọn test. Không chạy migration; luồng ghi trên MySQL thật đã được kiểm tra ngày 30/11 bằng dữ liệu thử riêng và dọn sạch. Kiểm tra chưa bao gồm lập hóa đơn hoặc thu tiền.


### Kiểm chứng MySQL thật — 30/11/2026

Đã kiểm tra thực tế luồng sản phẩm → nhập kho → đặt hàng/giữ hàng → Admin duyệt và xuất giao → hoàn thành → báo cáo trên `quan_ly_cua_hang_dien_tu`. Các con số thay đổi đúng theo nghiệp vụ; sản phẩm/đơn/phiếu nhập/tồn/khách hàng thử đã được dọn sau khi kiểm tra. Không chạy migration và không giữ bản ghi thử. Kiểm tra không bao gồm tạo hóa đơn hoặc thu tiền.

Đã kiểm tra thêm lập hóa đơn và xác nhận thu tiền trên MySQL thật: hóa đơn ban đầu chờ thanh toán, số tiền/phương thức đúng, xác nhận chuyển sang đã thanh toán và thao tác lặp lại không gây lỗi. Hóa đơn cùng toàn bộ đơn và dữ liệu thử đã được dọn. Không kiểm tra thanh toán qua cổng ngân hàng hoặc dòng tiền bên ngoài.
Các bảng và ghi chú cũ bên dưới ghi nhận tình trạng tại ngày 08/11/2026, giữ lại làm lịch sử; chúng không mô tả đầy đủ các cập nhật mới ở trên.
## Phạm vi hiện tại

User storefront cũng đã nối MySQL qua `CuaHangMySqlDAO`; không còn dùng `DemoShopDao` cho checkout. Đơn mới giữ số lượng còn bán; xuất giao mới trừ tồn vật lý.

.NET 10 Razor/Blazor, MySql.Data; GUI → BUS → hợp đồng DTO → DAO MySQL. Admin giữ xác thực một tài khoản cục bộ. User storefront và checkout dùng MySQL; đơn chờ giữ số lượng khả dụng cho khách. Solution tiếp tục chia thành các project riêng.

## Các module

| Module | Đã triển khai | Kiểm chứng / giới hạn |
|---|---|---|
| Đăng nhập | Một Admin cục bộ, PasswordHasher, cookie HttpOnly, CSRF, giới hạn đăng nhập, session/đăng xuất | HTTP đúng/sai/ẩn danh/CSRF/đăng xuất đạt; không cần bảng tài khoản |
| Khách hàng | CustomerDAO MySQL, CRUD/validation/tìm kiếm/Reload cache | Đọc 10 hồ sơ; chưa thử ghi/xóa |
| Nhân viên | EmployeeDAO, ChucVu, CRUD/tìm kiếm | Đọc 10 hồ sơ; chưa thử ghi, schema không có địa chỉ/tình trạng |
| Nhà cung cấp | SupplierDAO, CRUD/tìm kiếm và dùng trong nhập hàng | Đọc 10 NCC; chưa thử ghi/xóa |
| Sản phẩm/loại | Thêm/sửa/ngừng bán, lọc, mã loại/trạng thái, tồn theo kho | Đọc 10 sản phẩm; chưa có CRUD đơn vị/ảnh, tên danh mục/ngưỡng tồn |
| Kho/nhập hàng | Sửa loaded; tồn theo kho/chi tiết phiếu; mã ghi phiếu+chi tiết+cộng tồn cùng transaction | Đọc 10 phiếu/10 chi tiết, tồn tổng 485; chưa thử ghi/rollback |
| Đơn hàng | Sửa List trong foreach; đọc chi tiết, kiểm tra chuyển trạng thái, transaction trừ tồn | Đọc 10 đơn/10 chi tiết; MaKho chưa được áp dụng, trừ tồn chưa thử |
| Hóa đơn | Sửa List trong foreach; lập từ đơn đã giao/hoàn thành; xác nhận thu tiền | Đọc 10 hóa đơn/10 chi tiết; chưa thử lập/thu tiền |
| Báo cáo | Khoảng ngày, chỉ hóa đơn đã thanh toán theo ngày hóa đơn | Năm 2026: 114.100.000 đồng, 10 hóa đơn; chưa có chi/lợi nhuận/ma trận quý |
| Khuyến mại/voucher | Chuẩn hóa PhanTram/SoTien, kiểm tra thời gian/chương trình/số lượt dùng | Đọc 10 chương trình/10 voucher; chưa thử ghi hoặc áp dụng toàn bộ giảm giá bán hàng |

## Kiểm tra 08/11/2026

Build solution: 0 lỗi, 0 cảnh báo. 19 smoke checks User còn lại pass (không phải test Admin). HTTP đăng nhập đúng/sai, thiếu CSRF, chặn ẩn danh và đăng xuất đều đạt. DAO chỉ đọc MySQL: 10 đơn + 10 chi tiết, 10 hóa đơn + 10 chi tiết, 10 phiếu nhập + 10 chi tiết, 10 dòng tồn kho tổng 485; 10 chương trình/10 voucher. Doanh thu hóa đơn đã thanh toán năm 2026: 114.100.000 đồng trên dữ liệu mẫu tại thời điểm kiểm tra.

Kiểm tra HTTP dùng host thử ở cổng riêng; kiểm tra DAO là chỉ đọc trực tiếp, không phải toàn bộ thao tác trình duyệt/Blazor. Host thử đã dừng, công cụ C# tạm ngoài repo đã xóa. Không dùng Computer Use.

## Dọn test — lịch sử 08/11/2026

Đã xóa 5 file CustomerChecks/EmployeeChecks/WarehouseChecks/OrderManagementChecks/PromotionChecks và 3 DemoCustomer/Employee/SupplierRepository chỉ dùng cho test Admin. Đã gỡ các lời gọi Admin và test NCC trong runner dùng chung. Lúc đó tools/SmartShop.SmokeTests còn giữ kiểm tra User/dữ liệu giả. Đến 29/11/2026 smoke suite và DAO giả đã được xóa sau lần chạy cuối; User hiện dùng MySQL.

## An toàn và phần chưa xong

Chưa kiểm thử ghi CRUD, lập/thu tiền hóa đơn, cộng/trừ tồn, rollback hoặc concurrency trên database riêng. Chưa áp dụng migration DON_HANG.MaKho. Chưa nghiệm thu toàn bộ đồ án, UI tương tác hoặc máy sạch. Không coi build/HTTP 200/dữ liệu giả là bằng chứng nghiệp vụ ghi MySQL.

- Không chạy INSERT/UPDATE/DELETE hoặc migration trong đợt sửa/kiểm tra này.
- Database/QuanLyCuaHangDienTu_MySQL.sql có DROP TABLE: không chạy lại trên database hiện có.
- Database/migrations/2026-03-Admin-Auth-Order-Warehouse.sql hiện chỉ thêm MaKho/index/FK vào DON_HANG, không tạo TAI_KHOAN_ADMIN, chưa chạy.
- Đăng nhập dùng hash trong GUI/admin/Security/AdminLoginService.cs; có thể override Admin:Username/Admin:PasswordHash qua User Secrets. Không ghi mật khẩu thô hoặc chuỗi kết nối vào tài liệu/Git.
- Ngoài phần đã làm: User checkout thật, Excel/PDF, VAT/tham số, hoàn trả sau giao, báo cáo nâng cao, ảnh mới, gom project và máy sạch chưa nghiệm thu.

## Chạy

```powershell
dotnet run --project GUI/user/SmartShop.User.csproj --launch-profile http
```

HTTP mặc định http://localhost:5264; HTTPS profile dùng https://localhost:7040. Mở /admin/login. Kết nối đọc ConnectionStrings:SmartShop, fallback SMARTSHOP_DB_CONNECTION; UserSecretsId SmartShop.Admin.Local. Tài khoản/mật khẩu do quản trị viên giữ riêng.


Trang Admin /admin/statistics có riêng báo cáo doanh thu đã có sẵn và một vùng nội dung trống để tiếp tục bố trí. Mục Thống kê nằm cuối thanh điều hướng Admin desktop/mobile; Tổng quan vẫn giữ dashboard.


Trang Thống kê hiện nối chỉ số đơn hoàn thành từ ThongKeBUS và biểu đồ đường doanh thu theo 12 tháng từ MySQL; dashboard tổng quan cũng hiển thị số đơn hoàn thành cả năm cùng biểu đồ. Seed SQL tham chiếu có 7 đơn trạng thái Đã giao (báo cáo tính là đơn hoàn thành); chưa thay đổi dữ liệu MySQL đang dùng.


Build sau khi thêm biểu đồ: dotnet build SmartShop.slnx --no-restore thành công, 0 cảnh báo và 0 lỗi. Chưa ghi hoặc cập nhật dữ liệu MySQL; seed hiện có bảy đơn đã giao để báo cáo doanh thu sử dụng.
