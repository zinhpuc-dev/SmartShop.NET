# Ghép giao diện web mobile vào develop

**Người phụ trách:** Triết
**Trạng thái:** Đang làm
**Cập nhật lần cuối:** 29/11/2026

## Cập nhật hiện tại — 29/11/2026

User storefront dùng `CuaHangMySqlDAO` qua `ICuaHangDAO`/`CuaHangBUS`, đọc danh mục từ MySQL đã cấu hình trong User Secrets. Đã thêm trang dùng chung cho `/`, `/products`, `/favorites`; kiểm tra HTTP 200 và `/products` render 10 sản phẩm từ database. Chỉ kiểm tra đọc, chưa gửi đơn hoặc ghi dữ liệu.

### Mốc triển khai và kiểm chứng

- [x] Build toàn bộ `SmartShop.slnx`: 0 cảnh báo, 0 lỗi.
- [x] Khôi phục route trang chủ và danh sách sản phẩm, dùng catalog từ MySQL qua BUS/DAO.
- [x] GET `/`, `/products`, `/favorites`, `/cart`: đều trả HTTP 200; `/products` có 10 product card.
- [x] Xóa `GioHang.razor` trùng route và nội dung với `Cart.razor`.
- [ ] Nghiệm thu tương tác desktop/mobile; chưa kiểm thử checkout ghi đơn, trừ tồn hoặc các thao tác CRUD.
> Các mô tả và số test ngày cũ bên dưới là lịch sử. Không đánh dấu hoàn tất các yêu cầu rộng hơn phần đã làm/kiểm chứng.

## Việc cần làm

- [x] Gộp giao diện đã làm vào develop, giữ nguyên các file đã pull từ origin/develop.
- [x] Đặt giao diện khách hàng trong User và quản trị trong Admin.
- [x] Đặt mã DTO–BUS–DAO demo trong Database/src.
- [x] Giữ state chung khi điều hướng User/Admin, khai báo route /admin từ Razor assembly.
- [x] Build thành công và qua 14 kiểm tra nghiệp vụ.
- [x] Kiểm tra trình duyệt sau khi chuyển sườn: User mở được, thêm vào giỏ, Admin dùng cùng state và truy cập trực tiếp /admin thành công.
- [x] Chuẩn bị gộp trên develop và chỉ định đích push HEAD:develop theo yêu cầu.

## Ghi chú

Nguồn giao diện: feature/web-mobile-gui (d26c183). Sườn remote: da1d503. Các thay đổi so với source remote chỉ là file mới, không sửa hoặc xóa file gốc. Tài liệu chạy tại docs/KIEN_TRUC_WEB_MOBILE.md. Không cập nhật TONG_QUAN.md hoặc checklist của thành viên khác theo yêu cầu giữ nguyên file đã pull.

Build: thành công, 0 lỗi; có cảnh báo NU1900 do không truy cập được dịch vụ kiểm tra gói NuGet. Lệnh build mở rộng cần mạng đã bị người dùng từ chối, không chạy lại.


## Nhật ký cập nhật

| 08/11/2026 | Codex (hỗ trợ nhóm) | Đồng bộ trạng thái Admin MySQL và bằng chứng kiểm tra | Codex | Chưa kiểm thử ghi, migration chưa chạy |
