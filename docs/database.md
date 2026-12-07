# Cơ sở dữ liệu

SQL Server, tạo bằng EF Core migration (`backend/ElectronicsStore.Api/Data/Migrations`).
Tiền lưu kiểu `bigint`, đơn vị VND. Trạng thái (enum) lưu dạng chữ, ví dụ `PendingConfirmation`.

## Tài khoản (ASP.NET Core Identity)

| Bảng | Ghi chú |
|---|---|
| `AspNetUsers` (`AppUser`) | Thêm `FullName`, `CreatedAt` |
| `AspNetRoles` | Có sẵn `Admin`, `Customer` |
| `AspNetUserRoles`, `AspNetUserClaims`, ... | Bảng phụ của Identity |

## Sản phẩm

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `Categories` | Name, Slug, ParentId, IsActive | Có danh mục cha. Có sẵn 5 danh mục mẫu |
| `Brands` | Name, Slug, LogoUrl | Có sẵn 5 thương hiệu mẫu |
| `Products` | Name, Slug, ShortDescription, Description, Specifications (JSON), ThumbnailUrl, CategoryId, BrandId, IsActive | Sản phẩm chung, ví dụ "iPhone 16" |
| `ProductVariants` | ProductId, Name, Sku, Color, Storage, Price, OriginalPrice, StockQuantity, ImageUrl, IsActive | Giá và tồn kho nằm ở đây. Giỏ và đơn trỏ vào biến thể (`variantId`) |
| `ProductImages` | ProductId, Url, SortOrder | Nhiều ảnh cho một sản phẩm |

## Mua hàng

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `Carts` | UserId (duy nhất), Version, UpdatedAt | Mỗi tài khoản một giỏ. `Version` dùng làm `cartVersion` |
| `CartItems` | CartId, VariantId, Quantity | Mỗi biến thể một dòng |
| `Coupons` | Code, DiscountType (`FixedAmount`/`Percent`), DiscountValue, MaxDiscountAmount, MinOrderAmount, StartsAt, EndsAt, UsageLimit, UsedCount, IsActive | Mã giảm giá |
| `Orders` | OrderNumber, UserId, RecipientName, Phone, AddressLine, Note, PaymentMethod, OrderStatus, PaymentStatus, Subtotal, DiscountAmount, ShippingFee, TotalAmount, CouponCode, IdempotencyKey, CreatedAt, PaidAt | Thông tin giao hàng và tiền lưu tại thời điểm đặt |
| `OrderItems` | OrderId, ProductId, VariantId, ProductName, VariantName, UnitPrice, Quantity, LineTotal | Lưu tên và giá lúc mua |
| `Payments` | OrderId, Provider, Status, Amount, TxnRef, ProviderTransactionNo, ResponseCode, PaymentUrl, ExpiresAt, PaidAt | Mỗi lần thanh toán VNPay |

## Trạng thái

- `OrderStatus`: `PendingPayment`, `PendingConfirmation`, `Confirmed`, `Shipping`, `Delivered`, `Cancelled`
- `PaymentStatus` (của đơn): `Unpaid`, `Paid`
- `PaymentMethod`: `Cod`, `VnPay`
- `PaymentAttemptStatus` (của từng lần VNPay): `Pending`, `Succeeded`, `Failed`, `Cancelled`, `Expired`

Tên trường bám theo đề xuất API mua hàng của Phương (`docs/api-mua-hang-admin.md`). Khi trả JSON, API đổi sang dạng
`snake_case` như `pending_confirmation` nếu nhóm chốt theo đề xuất đó.

## Quy tắc xóa

- Không xóa được danh mục, thương hiệu khi còn sản phẩm.
- Không xóa cứng sản phẩm hoặc biến thể đã có trong đơn hàng, chỉ ẩn bằng `IsActive = false`.
- Xóa sản phẩm chưa bán thì xóa luôn biến thể và ảnh.
