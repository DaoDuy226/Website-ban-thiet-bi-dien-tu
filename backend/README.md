# Back-end (ASP.NET Core, .NET 10)

## Cấu trúc

```
backend/
  ElectronicsStore.slnx            Solution (mở bằng Visual Studio 2026 / Rider / VS Code)
  ElectronicsStore.Api/
    Program.cs                     Cấu hình DI + pipeline
    Extensions/                    Cấu hình JWT, CORS, Swagger
    Controllers/                   Các API controller
    Services/                      Nghiệp vụ: giá và khuyến mãi, đơn hàng, VNPay, chat Gemini
    Dtos/                          Dữ liệu nhận vào và trả ra của API
    Entities/                      Các bảng dữ liệu (Product, Order...)
    Data/AppDbContext.cs           DbContext, dữ liệu mẫu (role, danh mục, thương hiệu)
    Data/Configurations/           Cấu hình độ dài cột, khóa, index cho từng bảng
    Data/Migrations/               Migration do EF Core sinh ra, KHÔNG sửa tay
    appsettings.json               Cấu hình chung (không chứa bí mật)
    appsettings.Development.example.json   File mẫu, copy ra appsettings.Development.json
    SeedData/seed-data.json        30 sản phẩm mẫu
  ElectronicsStore.Api.Tests/      Unit test và test tích hợp (xUnit)
```

## Chạy lần đầu

Cần cài .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0

macOS: SQL Server chạy bằng Docker (xem mục "SQL Server trên macOS" bên dưới), lệnh `copy` thay bằng `cp`.

```powershell
cd backend\ElectronicsStore.Api
copy appsettings.Development.example.json appsettings.Development.json
# mở appsettings.Development.json, đổi Jwt:Key (>= 32 ký tự) và chuỗi kết nối SQL Server cho máy mình
cd ..
dotnet tool restore
dotnet ef database update --project ElectronicsStore.Api   # tạo database và các bảng
dotnet run --project ElectronicsStore.Api --launch-profile https
```

Trình duyệt tự mở Swagger tại https://localhost:7140/swagger.
Thử nhanh: `GET /api/health` trả về `{"status":"ok"}`.

`appsettings.Development.json` đã nằm trong `.gitignore`, không commit file này.

## Đã cấu hình sẵn

- **JWT Bearer**: mục `Jwt` (Key, Issuer, Audience, ExpiresInMinutes).
- **CORS**: ở Development tự cho phép `http://localhost:5173` và `https://localhost:5173` (Vite). Khi đặt `Cors:AllowedOrigins` thì chỉ dùng đúng danh sách đó.
- **Swagger**: có nút Authorize để dán token.
- **EF Core (SQL Server) + Identity**: `AppDbContext` kế thừa `IdentityDbContext<AppUser>`, 3 role `Admin`, `Customer`, `Marketing`. Cả 3 role nằm trong migration.

## Đăng nhập, phân quyền (JWT)

| API | Ai gọi được | Gửi | Trả về |
|---|---|---|---|
| `POST /api/auth/register` | Mọi người | `fullName`, `email`, `password` (>= 6 ký tự), `phoneNumber` (tùy chọn) | `201` + thông tin user, role `Customer` |
| `POST /api/auth/login` | Mọi người | `email`, `password` | `200` + `{ accessToken, tokenType, expiresAt, user }` |
| `GET /api/auth/me` | Đã đăng nhập | Header `Authorization: Bearer <accessToken>` | `200` + `{ id, email, fullName, phoneNumber, roles, createdAt }` |

- Lỗi trả về dạng `application/problem+json`, có `code` và `message` (tiếng Việt): `VALIDATION_ERROR` (400, kèm `errors` theo tên trường),
  `INVALID_CREDENTIALS` (401), `AUTH_REQUIRED` (401, thiếu/sai/hết hạn token), `FORBIDDEN` (403, sai role),
  `ACCOUNT_LOCKED` (403, sai mật khẩu 5 lần, khóa 5 phút), `EMAIL_TAKEN` (409). `detail` và `message` luôn có cùng nội dung, front-end đọc trường nào cũng được.
- Mã lỗi chung cho mọi API: `BAD_REQUEST` (400), `NOT_FOUND` (404), `METHOD_NOT_ALLOWED` (405), `PAYLOAD_TOO_LARGE` (413),
  `UNSUPPORTED_MEDIA_TYPE` (415), `INTERNAL_ERROR` (500). Chi tiết lỗi 500 chỉ nằm trong log của server.
- Đăng nhập và đăng ký bị giới hạn theo IP, vượt mức trả `429 AUTH_RATE_LIMITED` kèm header `Retry-After`.
- Token sống `Jwt:ExpiresInMinutes` phút (mặc định 120). Claim: `sub` (id user), `email`, `name`, `role`, `stamp`.
- Token hết hiệu lực ngay khi tài khoản bị đổi role, đổi mật khẩu, khóa dài hạn hoặc xóa (so claim `stamp` với database ở mỗi request).
  Khóa tạm 5 phút do nhập sai mật khẩu chỉ chặn đăng nhập mới, không làm mất phiên đang dùng.
- Trong controller:
  ```csharp
  [Authorize]                              // cần đăng nhập
  [Authorize(Roles = AppRoles.Admin)]      // chỉ admin
  [Authorize(Roles = AppRoles.AdminOrMarketing)]   // admin hoặc marketing
  var userId = User.GetUserId();           // using ElectronicsStore.Api.Common;
  ```
- **Tài khoản admin** được tạo tự động khi API khởi động, lấy từ mục `SeedAdmin` (`Email`, `Password`) trong
  `appsettings.Development.json` của máy mình. Nếu email đã có tài khoản thì API không tự nâng quyền
  mà chỉ ghi cảnh báo. Muốn cấp role cho tài khoản đó thì thêm `"GrantToExistingUser": true` vào mục `SeedAdmin`.
- **Tài khoản marketing** tạo tương tự từ mục `SeedMarketing`. Bỏ trống `Email` hoặc `Password` thì bỏ qua bước này.
- Admin xem người dùng ở `GET /api/admin/users` và đổi role `Customer`/`Marketing` ở `PUT /api/admin/users/{id}/roles`.
  Người vừa được đổi role bị đăng xuất, đăng nhập lại sẽ có role mới.

## Các mục cấu hình khác

| Mục | Mặc định | Ý nghĩa |
|---|---|---|
| `SeedCatalog:Enabled` | `false` | `true` thì thêm 30 sản phẩm mẫu khi API khởi động. Chỉ có tác dụng ở môi trường Development, sản phẩm đã có thì bỏ qua |
| `Gemini:ApiKey` | trống | Khóa cho chat tư vấn. Lưu bằng User Secrets, xem [hướng dẫn chat](../docs/chatbox-gemini-setup.md). Thiếu khóa thì `POST /api/chat` trả `503 CHAT_NOT_CONFIGURED`, các API khác vẫn chạy |
| `Gemini:Model`, `Gemini:TimeoutSeconds`, `Gemini:MaxOutputTokens`, `Gemini:Temperature` | `gemini-3.5-flash-lite`, 25, 1024, 0.6 | Model và giới hạn mỗi câu trả lời. `MaxOutputTokens` từ 1 đến 8192, `Temperature` từ 0 đến 2, sai thì API báo lỗi khi khởi động |
| `Chat:RateLimit:PermitLimit`, `Chat:RateLimit:WindowSeconds` | 10, 60 | Mỗi địa chỉ IP được hỏi tối đa 10 câu trong 60 giây |
| `Chat:RateLimit:GlobalPermitLimit` | 60 | Tổng số câu cả website được hỏi trong khoảng thời gian trên |
| `Auth:RateLimit:LoginPermitLimit`, `RegisterPermitLimit`, `WindowSeconds` | 10, 5, 60 | Số lần đăng nhập và đăng ký mỗi địa chỉ IP trong 60 giây |
| `Reviews:RequireDeliveredOrder` | `true` | Chỉ khách đã nhận hàng mới được đánh giá. Đặt `false` khi cần demo nhanh |
| `VnPay` | trống | Xem mục VNPay bên dưới |

## Khi đưa API lên server

Đặt bằng biến môi trường, dấu `:` đổi thành `__`:

| Biến | Ví dụ | Ý nghĩa |
|---|---|---|
| `Cors__AllowedOrigins__0` | `https://shop.example.com` | Bắt buộc. Ngoài Development không có origin mặc định, thiếu thì trình duyệt chặn front-end gọi API |
| `AllowedHosts` | `api.example.com` | Tên miền API chấp nhận, nhiều tên cách nhau bằng `;`. Mặc định `*` nhận mọi tên, mà link ảnh trả về được ghép từ tên miền của request |
| `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0` | `10.0.0.5`, `10.0.0.0/8` | Chỉ cần khi proxy nằm ở máy khác. Không khai báo thì mọi khách bị tính chung một IP khi giới hạn số lần gọi. Proxy cùng máy được tin sẵn |
| `ForwardedHeaders__ForwardLimit` | `2` | Số lớp proxy nối tiếp, mặc định 1 |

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

## Chạy test

Chạy trong thư mục `backend`:

```bash
dotnet test ElectronicsStore.slnx
```

Các test cần SQL Server tự bỏ qua (Skipped) khi chưa đặt biến môi trường. Muốn chạy chúng thì tạo database test riêng,
chạy migration lên database đó rồi đặt:

| Biến | Dùng cho |
|---|---|
| `COUPON_TEST_CONNECTION_STRING`, `COUPON_TEST_ALLOWED_SERVER` | Mã giảm giá, flash sale, đơn hàng, VNPay. Database phải tên `ElectronicsStore_CouponTests` |
| `CATALOG_TEST_CONNECTION_STRING`, `CATALOG_TEST_ALLOWED_SERVER` | Seed sản phẩm. Database phải tên `ElectronicsStore_CatalogTests`, chỉ chạy được trên Windows (Integrated Security) |

`*_ALLOWED_SERVER` là tên SQL Server lấy từ `SELECT @@SERVERNAME`. Không trỏ các biến này vào database đang dùng, vì test có ghi và xóa dữ liệu.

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

## VNPay (tùy chọn)

VNPay chỉ cần cấu hình nếu muốn dùng phương thức thanh toán VNPay. Backend vẫn khởi động và Auth, Catalog, COD cùng Admin vẫn dùng được khi chưa có VNPay credentials. Khi checkout chọn VNPay, cấu hình thiếu hoặc không hợp lệ sẽ được từ chối với `503 VNPAY_NOT_CONFIGURED`.

Ở Development, cấu hình `VnPay:ReturnUrl` và `VnPay:Sandbox:GatewayUrl` trong `ElectronicsStore.Api/appsettings.Development.json` (có thể dựa trên file mẫu), rồi lưu thông tin merchant riêng tư bằng User Secrets. Chạy từ thư mục `backend`:

```powershell
dotnet user-secrets set "VnPay:Sandbox:TmnCode" "<TMN_CODE_8_KY_TU>" --project ElectronicsStore.Api
dotnet user-secrets set "VnPay:Sandbox:HashSecret" "<SANDBOX_HASH_SECRET>" --project ElectronicsStore.Api
```

`VnPay:Sandbox:TmnCode` là mã merchant Sandbox gồm đúng 8 ký tự; `VnPay:Sandbox:HashSecret` là secret do VNPay cấp. Không đưa secret thật vào README, appsettings hoặc source control. Environment Variable `VnPay__Sandbox__HashSecret` được ưu tiên hơn User Secrets.

`VnPay:ReturnUrl` phải là HTTPS URL của trang kết quả phía frontend (`https://<frontend-host>/payments/vnpay/return`) mà trình duyệt mở sau khi thanh toán; trang này sẽ gọi `GET /api/payments/vnpay/return` để kiểm tra giao dịch. Đăng ký `https://<backend-host>/api/payments/vnpay/ipn` trên VNPay để nhận thông báo server-to-server (IPN). `VnPay:Sandbox:GatewayUrl` phải là HTTPS payment endpoint Sandbox chính thức; validator kiểm tra host Sandbox chính thức của VNPay.

Production cần thông tin cấu hình chính thức từ VNPay merchant, gồm gateway URL và host kỳ vọng, ReturnUrl, TmnCode và HashSecret. Đặt `VnPay:Production:ExpectedGatewayHost` khớp host trong gateway URL. Không tự suy đoán hoặc dùng gateway host Production lấy từ ví dụ không chính thức.
