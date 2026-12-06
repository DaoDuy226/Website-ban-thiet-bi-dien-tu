# Back-end (ASP.NET Core, .NET 10)

## Cấu trúc

```
backend/
  ElectronicsStore.slnx            Solution (mở bằng Visual Studio 2026 / Rider / VS Code)
  ElectronicsStore.Api/
    Program.cs                     Cấu hình DI + pipeline
    Extensions/                    Cấu hình JWT, CORS, Swagger
    Controllers/                   Các API controller
    appsettings.json               Cấu hình chung (không chứa bí mật)
    appsettings.Development.example.json   File mẫu, copy ra appsettings.Development.json
```

## Chạy lần đầu

Cần cài .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0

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
- **EF Core (SQL Server) + Identity**: đã cài package, phần đăng ký trong `Program.cs` đang để comment,
  sẽ bật khi có `AppDbContext`.
