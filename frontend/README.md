# Front-end Shop Điện Tử Se347.R13 (React + Vite)

Giao diện cửa hàng và trang quản trị. Dữ liệu lấy từ Web API trong thư mục [backend](../backend/README.md).

## Chạy ứng dụng

Cần Node.js 20.19+ (hoặc 22.12+) và npm. Chạy back-end trước, sau đó:

```bash
cd frontend
cp .env.example .env.local      # Windows PowerShell: Copy-Item .env.example .env.local
npm install
npm run dev
```

Mở URL Vite hiển thị trong terminal (mặc định `http://localhost:5173`).

| Biến trong `.env.local` | Ý nghĩa |
|---|---|
| `VITE_API_BASE_URL` | Địa chỉ API, mặc định `https://localhost:7140/api` |
| `VITE_VNPAY_ENABLED` | `true` để hiện phương thức VNPay ở trang thanh toán, chỉ bật khi back-end đã cấu hình VNPay |
| `VITE_VNPAY_GATEWAY_URL` | URL cổng VNPay (chỉ gồm origin và path) khớp với back-end, mặc định Sandbox |

Nếu trình duyệt báo lỗi chứng chỉ của API, chạy `dotnet dev-certs https --trust` rồi mở lại trình duyệt.

## Các lệnh khác

```bash
npm run lint     # kiểm tra lỗi code bằng oxlint
npm test         # chạy test bằng node --test
npm run build    # đóng gói vào dist/
```

CI chạy cả ba lệnh này cho mỗi pull request.

## Cấu trúc

```text
src/
  api/client.js     Axios instance, tự gắn Authorization: Bearer <token>
  App.jsx           Khai báo route và quyền vào trang quản trị
  components/       Layout, chat tư vấn, ô tìm kiếm, RequireRole...
    catalog/ detail/ home/   Khối giao diện của trang danh mục, chi tiết, trang chủ
  pages/            Mỗi trang một file
  services/         Hàm gọi API theo từng nhóm chức năng
  data/             Hằng số và hàm xử lý dữ liệu hiển thị
  utils/            Định dạng tiền, ngày giờ, flash sale, giao diện sáng/tối
  styles/           CSS theo nhóm trang
```

## Các trang

| Đường dẫn | Trang | Ai vào được |
|---|---|---|
| `/`, `/products`, `/categories/:categorySlug`, `/products/:slug`, `/compare` | Trang chủ, danh mục, chi tiết, so sánh | Mọi người |
| `/login`, `/register` | Đăng nhập, đăng ký | Mọi người |
| `/account`, `/wishlist`, `/cart`, `/checkout`, `/orders`, `/orders/:orderId` | Tài khoản, yêu thích, giỏ hàng, đặt hàng, đơn của tôi | Dữ liệu cần đăng nhập |
| `/payments/vnpay/return`, `/orders/:orderId/payment-result` | Kết quả thanh toán VNPay | Trang VNPay chuyển về; xem đơn cần đăng nhập |
| `/admin/dashboard`, `/admin/orders`, `/admin/products`, `/admin/users` | Tổng quan, đơn hàng, sản phẩm, phân quyền | Admin |
| `/admin/banners`, `/admin/flash-sales`, `/admin/coupons`, `/admin/promotions` | Banner, flash sale, mã giảm giá, thống kê khuyến mãi | Admin, Marketing |

Token đăng nhập lưu trong `localStorage` với khóa `mach_access_token`. Ẩn trang quản trị ở front-end chỉ để tiện dùng, back-end vẫn kiểm tra quyền ở từng API.
