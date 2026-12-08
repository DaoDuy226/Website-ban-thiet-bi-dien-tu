# Front-end Mạch (React + Vite)

Giao diện nền tảng cho website bán thiết bị điện tử: layout chung, trang chủ, đăng nhập/đăng ký và màn hình quản trị sản phẩm. Thiết kế tham chiếu nhận diện **Mạch** trong [tài liệu Figma phân hệ sản phẩm](../docs/figma-san-pham.md): nền `#F8FAFC`, xanh `#2563EB`, chữ `#0F172A`, font Be Vietnam Pro.

## Chạy ứng dụng

Cần Node.js 20.19+ và npm.

```powershell
cd frontend
Copy-Item .env.example .env.local
npm install
npm run dev
```

Mở URL Vite hiển thị trong terminal (mặc định `http://localhost:5173`). Để kết nối API, sửa `VITE_API_BASE_URL` trong `.env.local`; mặc định là `https://localhost:7140/api`, theo launch profile của back-end.

## Cấu trúc

```text
src/
  api/client.js            Axios instance và interceptor Bearer token
  components/SiteLayout.jsx Header, điều hướng, footer
  data/products.js         Dữ liệu sản phẩm mẫu cho trang chủ
  pages/
    HomePage.jsx            Trang chủ, tìm kiếm, lọc danh mục
    AuthPage.jsx            Đăng nhập và đăng ký
    AdminProductsPage.jsx   Bảng CRUD sản phẩm dạng xem trước
```

Axios tự gắn `Authorization: Bearer <token>` khi `mach_access_token` có trong `localStorage`. Đăng nhập/đăng ký gửi lần lượt `POST /auth/login` và `POST /auth/register`.

## Trạng thái tích hợp API

Backend hiện có `GET /api/health`; API xác thực và danh mục/quản trị chưa được triển khai. Vì vậy đăng nhập/đăng ký hiển thị lỗi API cho tới khi các endpoint được bổ sung. Trang quản trị là bản xem trước tương tác, thao tác CRUD chỉ thay đổi state trong bộ nhớ và không phân quyền hay lưu dữ liệu; không dùng như chức năng quản trị production.

Sản phẩm mẫu trên trang chủ và trang quản trị lấy từ `src/data/products.js`. Cập nhật các service khi hợp đồng API được nhóm chốt, đặc biệt lưu ý backend hiện chỉ có `/api/health`.
