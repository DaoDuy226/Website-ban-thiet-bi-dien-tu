# Chạy Chatbox Gemini trong môi trường phát triển

Chatbox hỗ trợ tư vấn chọn thiết bị, chẳng hạn so sánh nhu cầu học tập và chơi game. MVP không truy cập tồn kho, đơn hàng hoặc hồ sơ cá nhân. Dùng câu hỏi giả lập khi thử nghiệm và tránh nhập thông tin cá nhân.

## Trạng thái tích hợp

Trên `develop` tại commit `5e9c490`, widget storefront đã được gộp qua [PR #83](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/pull/83). Có thể mở giao diện và kiểm tra cách nhập, gửi, thử lại. `develop` chưa có `POST /api/chat`, nên gửi câu hỏi trên bản này chưa nhận được phản hồi Gemini. [#63 — API chat](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/63) và [#66 — Tích hợp đầu-cuối](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/66) theo dõi phần còn lại.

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

## 3. Cấu hình Gemini khi API chat đã có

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

Chọn một cách. Nếu cả hai cùng được cấu hình cho tiến trình, biến môi trường ưu tiên hơn User Secrets theo cấu hình mặc định của ASP.NET Core. `Gemini__ApiKey` là cách viết biến môi trường của `Gemini:ApiKey`. Tên khóa cấu hình model, model mặc định và timeout phía server cần lấy từ phần triển khai #63 sau khi merge. Widget hiện có timeout phía trình duyệt là 30 giây.

## 4. Kiểm tra request và phản hồi

`StoreChat` trên `develop` đang dùng định dạng dưới đây. Đối chiếu với Swagger và DTO của #63 trước khi dùng để nghiệm thu. `history` chỉ chứa các tin nhắn đã có phản hồi trong phiên. Widget gửi tối đa **20 tin nhắn**, tương ứng **10 cặp hỏi/đáp**, ngoài câu hỏi hiện tại. Ô nhập giới hạn **1.000 ký tự**. Widget bỏ `Authorization` khi gọi endpoint chat và không lưu hội thoại vào `localStorage` hay `sessionStorage`. [Mã widget](../frontend/src/components/StoreChat.jsx)

**Request dự kiến của frontend** — `POST /api/chat`, `Content-Type: application/json`.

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

Khi `POST /api/chat` đã xuất hiện trên Swagger, thử câu hỏi đầu tiên từ PowerShell. Lệnh gọi backend của ứng dụng, nơi đã cấu hình khóa ở bước 3.

```powershell
$request = @{ message = 'Gợi ý tiêu chí chọn laptop để học lập trình'; history = @() }
Invoke-RestMethod -Method Post -Uri 'https://localhost:7140/api/chat' `
  -ContentType 'application/json; charset=utf-8' -Body ($request | ConvertTo-Json -Depth 5)
```

## 5. Kiểm thử giao diện và xử lý lỗi

**Thử widget trên `develop` hiện tại.** Ở trang chủ hoặc danh mục, mở chat bằng bàn phím hoặc chuột. Thử `Shift+Enter` để xuống dòng, `Enter` để gửi, `Escape` để đóng và kiểm tra focus quay lại nút mở. Thử chuỗi trống hoặc trên 1.000 ký tự để kiểm tra nút gửi bị khóa. Thử gửi một câu hợp lệ. Khi backend hiện tại chưa có endpoint, widget hiển thị thông báo chưa nhận được phản hồi cùng **Thử lại** và **Sửa câu hỏi**. Dùng DevTools chọn viewport 320 px và kiểm tra panel, ô nhập, nút gửi đều nằm trong màn hình.

**Nghiệm thu sau khi #63 và #66 sẵn sàng.** Gửi hai câu hỏi có liên quan để kiểm tra ngữ cảnh. Trong Network, kiểm tra trình duyệt chỉ gửi câu hỏi và lịch sử đến `/api/chat` của ứng dụng, không có khóa Gemini hoặc JWT trong request chat. Trong lúc đang tải, nút gửi phải bị khóa. Khi thử lại sau lỗi, câu hỏi chỉ xuất hiện một lần. Tải lại trang để xác nhận hội thoại không được lưu.

| Hiện tượng | Cách kiểm tra |
|---|---|
| `404` tại `/api/chat` | Xác nhận đúng `VITE_API_BASE_URL` và phiên bản backend có endpoint chat. Mã `404` là kết quả dự kiến khi dùng API `develop` tại commit ghi ở đầu tài liệu. |
| CORS hoặc lỗi kết nối HTTPS | Mở `/api/health` trực tiếp, kiểm tra chứng chỉ dev và `Cors:AllowedOrigins`. Origin bao gồm cả scheme, host và cổng. |
| Câu hỏi quá dài hoặc lịch sử quá giới hạn | Khi API đã triển khai, xác nhận server trả lỗi validation rõ ràng theo #63. Widget chặn câu hỏi dài ngay tại ô nhập. |
| HTTP `429` | Widget hướng dẫn đợi rồi thử lại. Với #66, xác nhận ngưỡng và cửa sổ giới hạn từ cấu hình backend sau khi triển khai. Dùng kiểm thử kiểm soát hoặc phản hồi mô phỏng để xác minh thay vì gửi dồn request tới Gemini. |
| Thiếu/sai key, lỗi Gemini, mất mạng hoặc timeout | Sau khi có API, kiểm tra khóa và model ở cấu hình backend. Backend cần trả lỗi rõ ràng theo #63. Widget sẽ cho **Thử lại** hoặc **Sửa câu hỏi** nếu chưa nhận được phản hồi. |

## 6. Lệnh kiểm tra trước khi nghiệm thu

Chạy từ thư mục gốc repo. Các lệnh frontend dùng những script hiện có trong `package.json`.

```powershell
Set-Location frontend
npm run lint
npm run build
Set-Location ../backend
dotnet restore ElectronicsStore.slnx
dotnet build ElectronicsStore.slnx --configuration Release --no-restore
dotnet test ElectronicsStore.Api.Tests/ElectronicsStore.Api.Tests.csproj --configuration Release --no-build
```

Khi rà soát #62 sau merge, đối chiếu lại DTO, khóa cấu hình model, giới hạn lịch sử, ngưỡng rate limit và mã lỗi với code và Swagger. Chạy lại kịch bản desktop/mobile với API thật và ghi kết quả cùng những bước chưa chạy vào issue [#62](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/issues/62).
