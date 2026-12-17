# Website bán thiết bị điện tử

Đồ án nhóm: website bán thiết bị điện tử (điện thoại, laptop, phụ kiện...).

- **Back-end:** ASP.NET Core (.NET 10) Web API, EF Core, Identity, JWT, Swagger
- **Front-end:** React (Vite), Bootstrap, React Router, Axios
- **Thanh toán:** COD, VNPay sandbox

## Thành viên

| Thành viên | Vai trò |
|---|---|
| Nguyễn Đào Duy | Nhóm trưởng, Back-end nền tảng |
| Trương Sĩ Duy | Back-end sản phẩm |
| Nguyễn Trường Nguyên | Back-end mua hàng, thanh toán |
| Huỳnh Gia Phúc | Front-end nền tảng |
| Đặng Đăng Khoa | Front-end sản phẩm |
| Lê Huỳnh Thanh Phương | Front-end mua hàng, admin |

## Cấu trúc thư mục

```
backend/    ASP.NET Core Web API
frontend/   React (Vite)
docs/       Tài liệu: danh sách API, entity, hướng dẫn
```

## Quy trình làm việc (tóm tắt)

- `main`: chỉ chứa code ổn định, dùng để demo và deploy. Không ai push thẳng.
- `develop`: nhánh tích hợp. Mọi tính năng merge vào đây qua Pull Request.
- Mỗi người làm trên nhánh riêng tách từ `develop`, ví dụ `feature/be-auth`, `feature/fe-cart`.

Chi tiết quy tắc đặt tên nhánh, commit và Pull Request: xem [CONTRIBUTING.md](CONTRIBUTING.md).

## Bắt đầu

```bash
git clone <link-repo>
cd website-ban-thiet-bi-dien-tu
git checkout develop
git checkout -b feature/<ten-viec>
```

Cách chạy back-end và front-end sẽ được bổ sung trong `backend/README.md` và `frontend/README.md` khi dựng xong project.

## CI/CD

Workflow `.github/workflows/ci-cd.yml` chạy tự động cho pull request và push vào `develop` hoặc `main`:

- Frontend: `npm ci`, lint và build bằng Vite.
- Backend: restore và build solution .NET 10 bằng cấu hình Release.
- Khi push hoặc chạy thủ công, GitHub Actions đóng gói frontend trong `dist/` và API bằng `dotnet publish`, sau đó tải lên dưới dạng artifacts.
