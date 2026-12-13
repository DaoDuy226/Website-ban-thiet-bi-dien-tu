# Back-end (ASP.NET Core, .NET 10)

## Cấu trúc

```
backend/
  ElectronicsStore.slnx            Solution (mở bằng Visual Studio 2026 / Rider / VS Code)
  ElectronicsStore.Api/
    Program.cs                     Cấu hình DI + pipeline
    Extensions/                    Cấu hình JWT, CORS, Swagger
    Controllers/                   Các API controller
    Entities/                      Các bảng dữ liệu (Product, Order...)
    Data/AppDbContext.cs           DbContext, dữ liệu mẫu (role, danh mục, thương hiệu)
    Data/Configurations/           Cấu hình độ dài cột, khóa, index cho từng bảng
    Data/Migrations/               Migration do EF Core sinh ra, KHÔNG sửa tay
    appsettings.json               Cấu hình chung (không chứa bí mật)
    appsettings.Development.example.json   File mẫu, copy ra appsettings.Development.json
```

## Chạy lần đầu

Cần cài .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0

macOS: SQL Server chạy bằng Docker (xem mục "SQL Server trên macOS" bên dưới), lệnh `copy` thay bằng `cp`.

```powershell
cd backend\ElectronicsStore.Api
copy appsettings.Development.example.json appsettings.Development.json
# mở appsettings.Development.json, đổi Jwt:Key (>= 32 ký tự) và chuỗi kết nối SQL Server cho máy mình
dotnet run --launch-profile https
```

Trình duyệt tự mở Swagger tại https://localhost:7140/swagger.
Thử nhanh: `GET /api/health` trả về `{"status":"ok"}`.

`appsettings.Development.json` đã nằm trong `.gitignore`, không commit file này.

## Đã cấu hình sẵn

- **JWT Bearer**: mục `Jwt` (Key, Issuer, Audience, ExpiresInMinutes).
- **CORS**: cho phép `http://localhost:5173` (Vite). Thêm origin ở `Cors:AllowedOrigins`.
- **Swagger**: có nút Authorize để dán token.
- **EF Core (SQL Server) + Identity**: `AppDbContext` kế thừa `IdentityDbContext<AppUser>`, có sẵn 2 role `Admin`, `Customer`.

## Đăng nhập, phân quyền (JWT)

| API | Ai gọi được | Gửi | Trả về |
|---|---|---|---|
| `POST /api/auth/register` | Mọi người | `fullName`, `email`, `password` (>= 6 ký tự), `phoneNumber` (tùy chọn) | `201` + thông tin user, role `Customer` |
| `POST /api/auth/login` | Mọi người | `email`, `password` | `200` + `{ accessToken, tokenType, expiresAt, user }` |
| `GET /api/auth/me` | Đã đăng nhập | Header `Authorization: Bearer <accessToken>` | `200` + `{ id, email, fullName, phoneNumber, roles, createdAt }` |

- Lỗi trả về dạng `application/problem+json`, có `code` và `message` (tiếng Việt): `VALIDATION_ERROR` (400, kèm `errors` theo tên trường),
  `INVALID_CREDENTIALS` (401), `AUTH_REQUIRED` (401, thiếu/sai/hết hạn token), `FORBIDDEN` (403, sai role),
  `ACCOUNT_LOCKED` (403, sai mật khẩu 5 lần, khóa 5 phút), `EMAIL_TAKEN` (409).
- Token sống `Jwt:ExpiresInMinutes` phút (mặc định 120). Claim: `sub` (id user), `email`, `name`, `role`.
- Trong controller:
  ```csharp
  [Authorize]                              // cần đăng nhập
  [Authorize(Roles = AppRoles.Admin)]      // chỉ admin
  var userId = User.GetUserId();           // using ElectronicsStore.Api.Common;
  ```
- **Tài khoản admin** được tạo tự động khi API khởi động, lấy từ mục `SeedAdmin` (`Email`, `Password`) trong
  `appsettings.Development.json` của máy mình. Nếu email đã tồn tại thì chỉ gán thêm role `Admin`.

## Database và migration

Lần đầu (hoặc khi có migration mới từ `develop`), chạy trong thư mục `backend`:

```powershell
dotnet tool restore                                   # cài dotnet-ef đúng phiên bản của nhóm
dotnet ef database update --project ElectronicsStore.Api
```

Khi sửa/thêm entity:

```powershell
dotnet ef migrations add <TenMigration> --project ElectronicsStore.Api -o Data/Migrations
dotnet ef database update --project ElectronicsStore.Api
```

Quy tắc: mỗi PR tối đa 1 migration, đặt tên rõ nghĩa (ví dụ `AddProductReview`). Trước khi tạo migration
hãy `git pull origin develop` để tránh 2 người tạo migration chồng nhau.
Danh sách bảng xem ở [docs/database.md](../docs/database.md).

## SQL Server trên macOS (Docker)

SQL Server không cài trực tiếp được trên macOS, chạy bằng Docker Desktop. Máy chip Apple (M1–M4) cần bật
**Settings → General → Use Rosetta for x86_64/amd64 emulation on Apple Silicon** trong Docker Desktop.

```bash
docker run -d --name sqlserver --platform linux/amd64 \
  -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=<MatKhauManh@123>" \
  -p 1433:1433 -v sqlserver-data:/var/opt/mssql \
  mcr.microsoft.com/mssql/server:2022-latest
```

Chuỗi kết nối trong `appsettings.Development.json`:

```
Server=localhost,1433;Database=ElectronicsStoreDb;User Id=sa;Password=<MatKhauManh@123>;TrustServerCertificate=True;MultipleActiveResultSets=true
```

Mở lại máy: bật Docker Desktop rồi `docker start sqlserver`.
