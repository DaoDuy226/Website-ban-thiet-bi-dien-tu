# Kiểm thử tích hợp Marketing Staff

Issue #81 theo dõi lần chạy chung sau khi ghép các nhánh Marketing. Ghi commit, môi trường, người kiểm tra và kết quả cho từng ca. Giữ issue mở cho đến khi chạy xong với API và cơ sở dữ liệu của nhóm.

## Điều kiện chạy

1. Merge role Marketing (#74) trước. Sau đó cập nhật từng nhánh Banner (#75), Flash Sale (#76) và Coupon/Thống kê (#77) từ `develop`. Chủ nhánh backend kiểm tra migration của mình sau khi đồng bộ.
2. Kiểm tra migration trên cơ sở dữ liệu mới và một bản sao cơ sở dữ liệu đã có dữ liệu. Từ thư mục gốc, chạy `dotnet build backend/ElectronicsStore.slnx` và `dotnet test backend/ElectronicsStore.Api.Tests/ElectronicsStore.Api.Tests.csproj` với .NET 10. Project test này hiện có các ca VNPay. Chạy `npm ci`, `npm run lint` và `npm run build` trong `frontend`.
3. Chạy FE với `VITE_API_BASE_URL` trỏ tới môi trường thử nghiệm. Chuẩn bị tài khoản Admin, Marketing, Customer, một biến thể có tồn kho và một phương thức hủy đơn được backend hỗ trợ.

## Kịch bản cần xác nhận

| Kịch bản | Kết quả mong đợi |
| --- | --- |
| Admin gán rồi bỏ role Marketing, người nhận đăng nhập lại sau mỗi thay đổi | Phiên mới phản ánh vai trò mới. Customer không thể gán role hoặc truy cập API quản trị. |
| Marketing đăng nhập và truy cập trực tiếp các đường dẫn quản trị | Vào Khuyến mãi sau đăng nhập, thấy đúng bốn mục Marketing. Sản phẩm, đơn hàng và dashboard tổng bị chặn cả trên FE và API. |
| Admin dùng Banner, Flash Sale, Mã giảm giá và Khuyến mãi | Truy cập được bốn tính năng cùng sản phẩm, đơn hàng và dashboard tổng. |
| Banner | Tạo, sửa, upload, đổi thứ tự, bật/tắt. Kiểm tra banner ngoài lịch và banner bị tắt không xuất hiện ở trang chủ. Thử kéo thả desktop và nút đổi thứ tự ở mobile. |
| URL banner không hợp lệ | Thử `javascript:alert(1)` và `//example.org` cho đường dẫn ảnh hoặc liên kết. Form từ chối lưu và trang chủ không tạo liên kết từ dữ liệu URL không hợp lệ. |
| Flash sale | Tạo đợt hợp lệ, từ chối giá sale không hợp lệ hoặc lịch chồng. Kiểm tra giá, số còn lại và đồng hồ đếm ngược trên storefront. |
| Đặt và hủy đơn dùng flash sale cùng mã giảm giá | Đối chiếu giá ở giỏ, checkout và đơn. So sánh `SoldCount` trước khi đặt, sau khi đặt và sau khi hủy. Kiểm tra mã đã dùng không xóa được. |
| Gửi lại yêu cầu hủy cùng đơn | Lần hủy thứ hai không hoàn số lượng lần nữa. `SoldCount` và số liệu khuyến mãi giữ kết quả sau lần hủy đầu tiên. |
| Thống kê hiệu quả | Đối chiếu số đơn, tiền giảm, số lượng bán và doanh thu với các đơn trong khoảng ngày đã chọn. |

## Review chéo

| Phần | Người duyệt |
| --- | --- |
| Role và Banner API | Trương Sĩ Duy |
| Flash Sale API | Nguyễn Trường Nguyên |
| Coupon, thống kê và áp giá sale | Nguyễn Đào Duy |
| Banner và phân quyền FE | Đặng Đăng Khoa |
| Flash Sale FE | Lê Huỳnh Thanh Phương |
| Coupon và Khuyến mãi FE | Huỳnh Gia Phúc |

PR #82 đã chạy build, lint và Chrome với phản hồi mô phỏng cho phân quyền FE, tạo banner, upload, đổi thứ tự, bật/tắt và hiển thị trang chủ. Chạy lại bảng trên với backend và các phần FE đã hợp nhất từ #78, #79 và #80. Khi ghép, xác nhận lại payload đổi thứ tự và URL upload với #75 trước khi thực hiện ca banner.
