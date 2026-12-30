# Chạy Chatbox Gemini trong môi trường phát triển

Chatbox hỗ trợ tư vấn chọn thiết bị, chẳng hạn so sánh nhu cầu học tập và chơi game. MVP không truy cập tồn kho, đơn hàng hoặc hồ sơ cá nhân. Dùng câu hỏi giả lập khi thử nghiệm và tránh nhập thông tin cá nhân.

## Trạng thái tích hợp

Trên `develop` tại commit `ae7d3e4`, backend đã có `POST /api/chat` qua [PR #105](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/pull/105) và widget đã nối với API qua [PR #106](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/pull/106). [Issue #63](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/63) và [issue #66](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/66) đều đã đóng. Có thể kiểm tra validation, CORS và giới hạn tần suất trên backend local. Cần khóa Gemini dev hợp lệ để thử câu trả lời và ngữ cảnh qua dịch vụ thật.

## 1. Chuẩn bị

- Chạy tất cả khối lệnh PowerShell trong **PowerShell 7.1 trở lên (`pwsh`)**. Dùng `$PSVersionTable.PSVersion` để kiểm tra phiên bản. Điều này áp dụng cho cả lệnh nhập khóa có `-MaskInput` và lệnh gửi JSON tiếng Việt tới API. [Tài liệu PowerShell](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.utility/read-host?view=powershell-7.5#-maskinput)
- Cài .NET 10 SDK và SQL Server cho môi trường dev. Frontend cần Node.js `20.19.x` như CI, hoặc `22.12+` theo lockfile Vite, cùng npm.
- Nếu mới chạy backend, làm theo [Hướng dẫn backend](../backend/README.md) để tạo cấu hình local, đặt `Jwt:Key` cho dev, cấu hình SQL Server và áp dụng migration. Backend cần database dev sẵn sàng vì tạo role khi khởi động.
- Các lệnh trong tài liệu chạy từ thư mục gốc repo, trừ khi có bước `Set-Location` chỉ định thư mục khác.

## 2. Khởi động ứng dụng

Mở terminal backend ở thư mục gốc repo. Sau khi đã cấu hình kết nối tới cơ sở dữ liệu dev, áp dụng migration **trước khi khởi động backend**, nhất là lần đầu hoặc khi `develop` có migration mới. Backend cần các bảng Identity để tạo dữ liệu vai trò lúc khởi động. [Hướng dẫn migration của dự án](../backend/README.md#database-và-migration)

```powershell
Push-Location backend
dotnet tool restore
dotnet ef database update --project ElectronicsStore.Api
Pop-Location
```

Chỉ chạy lệnh khởi động sau khi `dotnet ef database update` thành công. `--launch-profile https` dùng môi trường `Development` và mở API tại `https://localhost:7140`.

```powershell
dotnet run --project backend/ElectronicsStore.Api --launch-profile https
```

Mở [Swagger của API local](https://localhost:7140/swagger) hoặc mở [GET /api/health](https://localhost:7140/api/health) để kiểm tra `status` là `ok`. Nếu trình duyệt báo chứng chỉ dev chưa tin cậy, chạy `dotnet dev-certs https --trust` trên Windows và tải lại. [Hướng dẫn chứng chỉ .NET](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs)

Mở terminal frontend khác. Giữ `.env.local` hiện có nếu đã cấu hình. Dùng `VITE_API_BASE_URL=https://localhost:7140/api` khi chạy với profile mặc định.

```powershell
Set-Location frontend
if (!(Test-Path .env.local)) { Copy-Item .env.example .env.local }
npm ci
npm run dev -- --host localhost --port 5173 --strictPort
```

Mở [storefront local](http://localhost:5173) và bấm **Mở chat tư vấn** ở góc dưới bên phải. Nếu đổi host hoặc cổng của Vite, thêm đúng origin vào `Cors:AllowedOrigins` trong cấu hình backend local. Khởi động lại tiến trình tương ứng sau khi đổi cấu hình.

## 3. Cấu hình Gemini

Lấy khóa dev từ dự án được nhóm cấp quyền hoặc [Google AI Studio](https://aistudio.google.com/apikey). Khóa chỉ dùng ở backend. Không đặt khóa vào biến `VITE_*`, `.env.local` của frontend, file mẫu, mã nguồn hay log. Ví dụ dưới đây nhập khóa trực tiếp trong terminal và không đưa giá trị khóa vào lệnh đã ghi trong lịch sử shell. [Hướng dẫn quản lý khóa Gemini](https://ai.google.dev/gemini-api/docs/api-key)

### Cách A — Biến môi trường theo phiên terminal

```powershell
$env:Gemini__ApiKey = Read-Host 'Nhập Gemini API key dành cho dev' -MaskInput
dotnet run --project backend/ElectronicsStore.Api --launch-profile https
```

Khi đã dừng backend, có thể xóa biến bằng `Remove-Item Env:Gemini__ApiKey` hoặc đóng terminal này.

### Cách B — .NET User Secrets

Project API đã có `UserSecretsId`. User Secrets được đọc trong `Development` và lưu ngoài repo. Dùng cho môi trường dev, nơi giá trị lưu trên máy không được mã hóa. [Hướng dẫn User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0)

```powershell
@{ 'Gemini:ApiKey' = (Read-Host 'Nhập Gemini API key dành cho dev' -MaskInput) } |
  ConvertTo-Json -Compress |
  dotnet user-secrets set --project backend/ElectronicsStore.Api
dotnet run --project backend/ElectronicsStore.Api --launch-profile https
```

Chọn một cách. Nếu cả hai cùng được cấu hình cho tiến trình, biến môi trường ưu tiên hơn User Secrets theo cấu hình mặc định của ASP.NET Core. `Gemini__ApiKey` là cách viết biến môi trường của `Gemini:ApiKey`.

| Khóa cấu hình backend | Mặc định trên `develop` |
| --- | --- |
| `Gemini:Model` | `gemini-3.5-flash-lite` |
| `Gemini:TimeoutSeconds` | 25 giây. Widget chờ tối đa 30 giây. |
| `Gemini:MaxOutputTokens` | 1.024 token |
| `Chat:RateLimit:PermitLimit` | 10 yêu cầu mỗi IP |
| `Chat:RateLimit:GlobalPermitLimit` | 60 yêu cầu cả website |
| `Chat:RateLimit:WindowSeconds` | 60 giây |

## 4. Kiểm tra request và phản hồi

`POST /api/chat` nhận JSON `{ message, history }`, trả `{ reply }` khi thành công và dùng được khi chưa đăng nhập. `message` bắt buộc và dài tối đa **1.000 ký tự**. Có thể gửi `history: []` cho lượt đầu. Lịch sử tối đa **20 tin nhắn**, tương ứng **10 cặp hỏi/đáp** trong widget, ngoài câu hỏi hiện tại. Mỗi tin lịch sử phải có `role` là `user` hoặc `assistant`, `content` có nội dung và dài tối đa **2.000 ký tự**. Phần tử `null` trong lịch sử bị từ chối. Widget gọi API của ứng dụng và giữ hội thoại trong bộ nhớ của phiên. [DTO và giới hạn](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/blob/ae7d3e412e9775c7b62a987fffaf705e712b8f4e/backend/ElectronicsStore.Api/Dtos/Chat/ChatDtos.cs) · [Dịch vụ phía frontend](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/blob/ae7d3e412e9775c7b62a987fffaf705e712b8f4e/frontend/src/services/chatService.js)

**Ví dụ yêu cầu** — `POST /api/chat`, `Content-Type: application/json`.

```json
{
  "message": "Mình chủ yếu lập trình và mang máy đi học. Nên ưu tiên gì?",
  "history": [
    { "role": "user", "content": "Mình tìm laptop để học công nghệ thông tin." },
    { "role": "assistant", "content": "Bạn thường mang laptop đi học hay dùng cố định?" }
  ]
}
```

**Phản hồi thành công mà widget đọc** — ví dụ minh họa.

```json
{ "reply": "Bạn có thể ưu tiên máy nhẹ, pin tốt và đủ RAM cho công cụ lập trình." }
```

Sau khi `/api/health` trả `ok`, gửi một câu hỏi từ PowerShell. Với khóa dev hợp lệ, mong đợi HTTP `200` và `reply` có nội dung. Nếu backend chưa có khóa, mong đợi HTTP `503` với `code` là `CHAT_NOT_CONFIGURED`.

```powershell
$request = @{ message = 'Gợi ý tiêu chí chọn laptop để học lập trình'; history = @() }
Invoke-RestMethod -Method Post -Uri 'https://localhost:7140/api/chat' `
  -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes(($request | ConvertTo-Json -Depth 5)))
```

## 5. Kiểm thử giao diện và xử lý lỗi

Ở trang chủ hoặc danh mục, mở chat bằng bàn phím hoặc chuột. Thử `Shift+Enter` để xuống dòng, `Enter` để gửi và `Escape` để đóng. Kiểm tra focus quay lại nút mở. Thử câu hỏi trống và giới hạn 1.000 ký tự. Trên desktop và viewport 390 px, kiểm tra panel, ô nhập và nút gửi nằm trong màn hình.

Với khóa dev hợp lệ, gửi hai câu hỏi có liên quan để kiểm tra ngữ cảnh. Trong Network, xác nhận trình duyệt gửi `message` và `history` đến `/api/chat` của ứng dụng mà không kèm khóa Gemini hoặc JWT. Khi đang chờ phản hồi, các nút gửi và thử lại phải bị khóa. Thử lại sau lỗi và kiểm tra câu hỏi chỉ hiện một lần. Tải lại trang để xác nhận hội thoại đã được xóa.

Lỗi API được trả dưới dạng `application/problem+json`. Dùng `code` để phân biệt các lỗi cùng mã HTTP.

| HTTP / `code` | Cách kiểm tra |
| --- | --- |
| `400 VALIDATION_ERROR` | Thử dữ liệu sai giới hạn hoặc lịch sử có vai trò không hợp lệ. Kiểm tra `errors` để biết trường nào cần sửa. |
| `429 CHAT_RATE_LIMITED` | Backend đã chạm giới hạn theo IP hoặc giới hạn chung của website. Đợi theo header `Retry-After`. Dùng backend local chưa có khóa hoặc môi trường mô phỏng để thử giới hạn. |
| `429 CHAT_QUOTA_EXCEEDED` | Gemini đã chạm hạn mức của dự án. Kiểm tra hạn mức dev và thử lại sau. |
| `503 CHAT_NOT_CONFIGURED` / `CHAT_INVALID_KEY` | Kiểm tra backend đã nhận đúng khóa dev, rồi khởi động lại tiến trình. |
| `502 CHAT_UPSTREAM_ERROR` / `CHAT_NETWORK_ERROR` / `CHAT_EMPTY_REPLY` | Thử lại hoặc sửa câu hỏi. Nếu lỗi lặp lại, kiểm tra kết nối phía backend và trạng thái dịch vụ Gemini. |
| `504 CHAT_TIMEOUT` | Gemini vượt thời gian chờ phía backend. Thử lại và đối chiếu `Gemini:TimeoutSeconds`. |
| `404` hoặc lỗi CORS/HTTPS | Kiểm tra có đúng bản `develop` đã chứa `/api/chat`, `VITE_API_BASE_URL`, chứng chỉ dev và `Cors:AllowedOrigins`. Origin gồm scheme, host và cổng. |

## 6. Lệnh kiểm tra trước khi nghiệm thu

Chạy từ thư mục gốc repo. Các lệnh frontend dùng những script hiện có trong `package.json`.

```powershell
Set-Location frontend
npm run lint
npm run test
npm run build
Set-Location ../backend
dotnet restore ElectronicsStore.slnx
dotnet build ElectronicsStore.slnx --configuration Release --no-restore
dotnet test ElectronicsStore.Api.Tests/ElectronicsStore.Api.Tests.csproj --configuration Release --no-build
```

## 7. Kết quả và bước còn lại

Đã kiểm tra trên `develop` tại `ae7d3e4`. Backend chạy cục bộ với cơ sở dữ liệu SQL Server riêng. Vì môi trường kiểm thử chưa có khóa Gemini dev, các ca HTTP sau chỉ gọi API của ứng dụng.

| Ca kiểm thử | Kết quả |
| --- | --- |
| Preflight từ `http://localhost:5173` | HTTP `204`, cho phép đúng origin và phương thức `POST`. |
| Câu hỏi 1.001 ký tự, lịch sử 21 tin, nội dung lịch sử 2.001 ký tự, vai trò `system` hoặc phần tử `null` | HTTP `400 VALIDATION_ERROR`. |
| Câu hỏi tiếng Việt hợp lệ, gửi khi chưa đăng nhập và backend chưa có khóa | HTTP `503 CHAT_NOT_CONFIGURED`. |
| Yêu cầu thứ 11 trong cùng cửa sổ giới hạn | HTTP `429 CHAT_RATE_LIMITED`, có `Retry-After`. |
| `GeminiChatServiceTests` và `ChatEndpointIntegrationTests` | **28/28 đạt**, gồm kiểm thử luồng thành công và lịch sử hội thoại với Gemini mô phỏng. |

Sau khi #106 đã merge, bước còn lại cho [issue #62](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/62) là cấu hình khóa Gemini dev hợp lệ ở backend, chạy hai lượt hỏi liên quan trên trình duyệt và ghi kết quả đối chiếu ngữ cảnh. Các ca mô phỏng và kiểm tra xử lý lỗi HTTP chưa xác nhận phản hồi từ dịch vụ Gemini thật.
