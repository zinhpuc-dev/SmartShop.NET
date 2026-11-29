# Ghép giao diện web mobile vào develop

**Người phụ trách:** Triết
**Trạng thái:** Đang làm
**Cập nhật lần cuối:** 30/11/2026

## Cập nhật nghiệp vụ — 29/11/2026

Đã nối User checkout MySQL vào flow nghiệp vụ. Đơn hàng và chi tiết được ghi trong transaction; số lượng đang chờ duyệt/xác nhận được trừ khỏi số lượng còn bán để giữ hàng. Hủy đơn trước khi Admin xuất giao chuyển trạng thái và giải phóng giữ hàng. Tồn vật lý trong `TON_KHO` chỉ bị trừ cùng transaction khi Admin bắt đầu giao; nếu giao thất bại, chỉ cộng lại khi Admin xác nhận hàng đã thực nhận về kho. Đơn thành công hoàn tất khi giao thành công. Phiếu nhập hiện có transaction ghi phiếu, chi tiết và cộng tồn.

Báo cáo Admin tính doanh thu theo tổng đơn hoàn thành, số lượng sản phẩm bán và chi phí phiếu nhập trong cùng khoảng ngày; chênh lệch hiển thị là doanh thu trừ chi phí nhập, không phải lợi nhuận kế toán. `DON_HANG.MaKho` được dùng nếu đã có sẵn, nhưng không bắt buộc để đặt đơn hoặc xuất kho; không chạy migration. Sau đó, ngày 30/11, đã kiểm tra luồng ghi bằng bản ghi riêng trên MySQL thật và xóa sạch dữ liệu thử.

Build `SmartShop.slnx` thành công: 0 cảnh báo, 0 lỗi. Smoke suite hiện có qua toàn bộ kiểm tra trên repository giả lập; sau đó đã xóa `tools/SmartShop.SmokeTests`, `tools/SmartShop.MySqlChecks` và DAO giả chỉ dùng cho test theo yêu cầu dọn dẹp. Smoke suite dùng repository giả lập. Việc kiểm tra ghi MySQL thật được thực hiện riêng ngày 30/11; bản ghi thử đã được xóa.
## Ghi nhận storefront — 08/11/2026 (lịch sử)

User storefront dùng `CuaHangMySqlDAO` qua `ICuaHangDAO`/`CuaHangBUS`, đọc danh mục từ MySQL đã cấu hình trong User Secrets. Đã thêm trang dùng chung cho `/`, `/products`, `/favorites`; kiểm tra HTTP 200 và `/products` render 10 sản phẩm từ database. Chỉ kiểm tra đọc, chưa gửi đơn hoặc ghi dữ liệu.


## Kiểm tra MySQL thật — 30/11/2026

Đã chạy qua BUS/DAO với cấu hình MySQL hiện có (`quan_ly_cua_hang_dien_tu`): tạo sản phẩm riêng, lập phiếu nhập 2 đơn vị, đặt đơn 1 đơn vị, duyệt, xuất giao và hoàn tất. Tồn vật lý: 0 → 2 sau nhập, vẫn 2 sau đặt/duyệt, còn 1 sau xuất giao. Catalog khả dụng giảm 2 → 1 ngay khi đặt. Báo cáo tăng đúng 1 đơn/1 sản phẩm, doanh thu +99đ và chi phí nhập +80đ. Sau kiểm tra đã xóa đơn, chi tiết, phiếu nhập, tồn, sản phẩm và khách hàng thử; cleanup xác nhận không còn các bản ghi chính. Không có migration/schema change.

### Kiểm tra hóa đơn và thu tiền — 30/11/2026

Trên MySQL thật, tạo đơn thử và hoàn tất giao hàng, lập hóa đơn qua `HoaDonBUS`/`HoaDonDAO`, xác nhận trạng thái ban đầu `Chờ thanh toán`, tổng tiền/phương thức, rồi chuyển sang `Đã thanh toán`. Gọi xác nhận thanh toán lần hai không gây lỗi. Đã xóa hóa đơn, đơn, phiếu nhập, tồn, sản phẩm và khách hàng thử; không còn bản ghi thử theo các khóa đã tạo.
### Mốc triển khai và kiểm chứng

- [x] Build toàn bộ `SmartShop.slnx`: 0 cảnh báo, 0 lỗi.
- [x] Khôi phục route trang chủ và danh sách sản phẩm, dùng catalog từ MySQL qua BUS/DAO.
- [x] GET `/`, `/products`, `/favorites`, `/cart`: đều trả HTTP 200; `/products` có 10 product card.
- [x] Xóa `GioHang.razor` trùng route và nội dung với `Cart.razor`.
- [ ] Nghiệm thu tương tác desktop/mobile; các thao tác đặt hàng, xuất giao và báo cáo đã được kiểm tra bằng dữ liệu thử trên MySQL thật rồi dọn sạch.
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

### Tách lớp báo cáo doanh thu — 30/11/2026

Đã chuyển truy vấn doanh thu/chi phí nhập sang `DAO/admin/ThongKeDAO.cs` theo hợp đồng `IThongKeDAO`; `BUS/admin/ThongKeBUS.cs` chịu trách nhiệm chuyển và kiểm tra kỳ; GUI Admin gọi `ThongKeBUS` độc lập với `DonHangBUS`. Đã gỡ các phương thức thống kê khỏi hợp đồng/DAO/BUS đơn hàng. Xác minh cuối: `dotnet build SmartShop.slnx --no-restore` thành công, 0 cảnh báo và 0 lỗi.


### Trang thống kê riêng — 30/11/2026

Đã tạo route /admin/statistics, chuyển báo cáo/bộ lọc doanh thu hiện có sang trang này và thêm vùng trống cho nội dung sẽ bố trí tiếp. Mục Thống kê đặt cuối thanh điều hướng desktop/mobile; dashboard Tổng quan vẫn giữ phần tổng quan.
