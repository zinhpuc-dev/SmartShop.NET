# SmartShop.NET

**SmartShop.NET** là dự án phần mềm quản lý cửa hàng điện tử, được xây dựng bằng C# và các công nghệ thuộc hệ sinh thái .NET. Dự án hướng đến việc hỗ trợ cửa hàng tổ chức và theo dõi những hoạt động thường ngày trên một hệ thống thống nhất, từ quản lý hàng hóa đến xử lý giao dịch và tra cứu thông tin.

## Giới thiệu

Trong hoạt động bán lẻ, thông tin sản phẩm, khách hàng, nhà cung cấp, nhân viên, hóa đơn và lượng hàng tồn có liên quan chặt chẽ với nhau. Khi các dữ liệu này được lưu trữ hoặc cập nhật rời rạc, việc tìm kiếm, đối chiếu và tổng hợp tình hình kinh doanh có thể mất nhiều thời gian. SmartShop.NET được định hướng như một ứng dụng hỗ trợ tập trung hóa các dữ liệu đó, giúp người dùng thao tác thuận tiện và giúp quá trình quản lý rõ ràng hơn.

Dự án tập trung vào bối cảnh một cửa hàng kinh doanh thiết bị điện tử. Các nghiệp vụ dự kiến bao gồm quản lý danh mục sản phẩm và đơn vị tính; lưu thông tin khách hàng, nhân viên và nhà cung cấp; ghi nhận quá trình nhập hàng và bán hàng; theo dõi tồn kho; tra cứu dữ liệu theo tiêu chí; và tổng hợp thông tin phục vụ việc xem xét hoạt động của cửa hàng. Phạm vi chức năng cụ thể sẽ được hoàn thiện dần theo yêu cầu của dự án và các học phần liên quan.

## Mục tiêu

SmartShop.NET vừa là sản phẩm phần mềm học tập, vừa là môi trường thực hành các bước xây dựng một ứng dụng hoàn chỉnh. Trong quá trình phát triển, nhóm hướng đến việc làm rõ yêu cầu, mô hình hóa dữ liệu và nghiệp vụ, thiết kế giao diện phù hợp với người dùng, tổ chức mã nguồn dễ theo dõi, và bảo đảm dữ liệu được xử lý nhất quán giữa các chức năng.

Dự án cũng tạo cơ hội để vận dụng C# và .NET vào một bài toán gần với hoạt động thực tế. Các quyết định về thiết kế và tổ chức chương trình được trình bày phù hợp với mục tiêu của từng học phần, đồng thời vẫn hướng tới một hệ thống có giao diện và trải nghiệm sử dụng nhất quán.

## Định hướng phát triển

Repository này là nền tảng chung để phát triển và trình bày SmartShop.NET theo các yêu cầu học phần khác nhau. Phần giao diện, nghiệp vụ sản phẩm và dữ liệu nền được định hướng nhất quán; cách thiết kế và tổ chức backend có thể thay đổi theo mục tiêu của từng hướng triển khai. Nhờ đó, mỗi phiên bản có thể thể hiện phương pháp thiết kế phù hợp mà vẫn cùng giải quyết một bài toán và phục vụ cùng phạm vi nghiệp vụ.

Trong quá trình thực hiện, nhóm ưu tiên tính dễ hiểu, khả năng bảo trì và sự rõ ràng trong cách tổ chức mã nguồn. Tài liệu, sơ đồ thiết kế, hướng dẫn sử dụng và kết quả kiểm thử sẽ được bổ sung cùng với các chức năng tương ứng để hỗ trợ việc phát triển, trình bày và bàn giao dự án.

## Công nghệ và phạm vi

- **Ngôn ngữ và nền tảng:** C# và .NET.
- **Lĩnh vực ứng dụng:** Quản lý cửa hàng bán lẻ thiết bị điện tử.
- **Mục đích:** Học tập, thực hành phân tích, thiết kế và phát triển phần mềm.

SmartShop.NET hiện được phát triển trong phạm vi đồ án học phần. Tính năng và mức độ hoàn thiện có thể được điều chỉnh theo yêu cầu môn học, phản hồi trong quá trình thực hiện và kết quả đánh giá. Mọi đóng góp cho dự án nên hướng đến việc giải quyết đúng nhu cầu nghiệp vụ, giữ trải nghiệm sử dụng nhất quán và giúp hệ thống dễ tiếp tục phát triển.

## Mã đang triển khai trên nhánh develop

Nhánh `develop` giữ phiên bản C# web/mobile bằng .NET 10 Razor/Blazor, tổ chức GUI–BUS–DAO–DTO và dùng MySQL. Solution đang chạy là `SmartShop.slnx`; source hiện ở `GUI/`, `BUS/`, `DAO/`, `DTO/`. Các thư mục `src/`, `Database/scripts`, `Database/diagrams` và tài liệu kiến trúc nhận từ `main` là sườn nền tảng chung; lần đồng bộ này chưa di chuyển các project đang có sang sườn đó.

- [Hướng dẫn cài đặt/chạy](docs/bao-cao/IV-huong-dan-cai-dat.md).
- [Nhật ký và tiến độ từng chức năng](progress/TONG_QUAN.md).
- [Báo cáo phần Triết và phạm vi kiểm chứng](docs/bao-cao/III-triet.md).
- [Kiểm tra MySQL trên database thử riêng](tools/SmartShop.MySqlChecks/README.md).
- [Quy ước các nhánh môn học từ main](docs/architecture/BRANCH-STRATEGY.md).

Báo cáo, nhật ký và hướng dẫn của phiên bản C# được giữ trên `develop`. Các tài liệu ghi mốc lịch sử cần được đọc cùng cập nhật mới nhất của từng chức năng. Chuỗi kết nối và thông tin đăng nhập cục bộ tiếp tục đặt ngoài Git.
