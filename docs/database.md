# Cơ sở dữ liệu

SQL Server, tạo bằng EF Core migration (`backend/ElectronicsStore.Api/Data/Migrations`).
Tiền lưu kiểu `bigint`, đơn vị VND. Trạng thái (enum) lưu dạng chữ, ví dụ `PendingConfirmation`.
Mọi cột thời gian lưu giờ UTC.

## Tài khoản (ASP.NET Core Identity)

| Bảng | Ghi chú |
|---|---|
| `AspNetUsers` (`AppUser`) | Thêm `FullName`, `CreatedAt` |
| `AspNetRoles` | `Admin`, `Customer` có sẵn trong migration, `Marketing` được tạo khi API khởi động |
| `AspNetUserRoles`, `AspNetUserClaims`, ... | Bảng phụ của Identity |

## Sản phẩm

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `Categories` | Name, Slug, ParentId, IsActive | Có danh mục cha. Có sẵn 5 danh mục mẫu |
| `Brands` | Name, Slug, LogoUrl | Có sẵn 5 thương hiệu mẫu |
| `Products` | Name, Slug, ShortDescription, Description, Specifications (JSON), ThumbnailUrl, CategoryId, BrandId, IsActive | Sản phẩm chung, ví dụ "iPhone 16" |
| `ProductVariants` | ProductId, Name, Sku, Color, Storage, Price, OriginalPrice, StockQuantity, ImageUrl, IsActive | Giá và tồn kho nằm ở đây. Giỏ và đơn trỏ vào biến thể (`variantId`) |
| `ProductImages` | ProductId, Url, SortOrder | Nhiều ảnh cho một sản phẩm |
| `Reviews` | ProductId, UserId, Rating (1–5), Comment, CreatedAt, UpdatedAt | Mỗi tài khoản đánh giá một sản phẩm một lần |
| `WishlistItems` | UserId, ProductId, CreatedAt | Sản phẩm yêu thích, mỗi sản phẩm một dòng cho mỗi tài khoản |

## Khuyến mãi

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `FlashSales` | Name, StartsAt, EndsAt, IsActive, CreatedAt, UpdatedAt | Một đợt flash sale, `EndsAt` phải sau `StartsAt` |
| `FlashSaleItems` | FlashSaleId, ProductVariantId, SalePrice, Quantity, SoldCount | Biến thể tham gia đợt. Database chặn `SoldCount` vượt `Quantity` |
| `Banners` | Title, Subtitle, ImageUrl, LinkUrl, SortOrder, IsActive, StartsAt, EndsAt | Banner trang chủ, số `SortOrder` nhỏ hiện trước |

## Mua hàng

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `Carts` | UserId (duy nhất), Version, UpdatedAt | Mỗi tài khoản một giỏ. `Version` dùng làm `cartVersion` |
| `CartItems` | CartId, VariantId, Quantity | Mỗi biến thể một dòng |
| `Coupons` | Code, DiscountType (`FixedAmount`/`Percent`), DiscountValue, MaxDiscountAmount, MinOrderAmount, StartsAt, EndsAt, UsageLimit, UsedCount, IsActive | Mã giảm giá |
| `Orders` | OrderNumber, UserId, RecipientName, Phone, AddressLine, Note, PaymentMethod, OrderStatus, PaymentStatus, Subtotal, DiscountAmount, ShippingFee, TotalAmount, CouponId, CouponCode, IdempotencyKey, CreatedAt, UpdatedAt, PaidAt | Thông tin giao hàng và tiền lưu tại thời điểm đặt |
| `OrderItems` | OrderId, ProductId, VariantId, FlashSaleItemId, ProductName, VariantName, ImageUrl, UnitPrice, Quantity, LineTotal | Lưu tên và giá lúc mua. `FlashSaleItemId` có giá trị khi mua theo giá flash sale |
| `Payments` | OrderId, Provider, Status, IsPrimary, Amount, TxnRef, ProviderTransactionNo, ResponseCode, PaymentUrl, ExpiresAt, PaidAt | Mỗi lần thanh toán VNPay. `IsPrimary` đánh dấu lần đã được ghi nhận cho đơn, tối đa một lần mỗi đơn |
| `PaymentReconciliationCases` | OrderId, DuplicatePaymentId, PrimaryPaymentId, Status, ResolvedAt, ResolutionNote | Khách trả tiền hai lần cho một đơn, chờ đối soát |
| `CancelledOrderPaymentReconciliations` | OrderId, PaymentId, Status, ResolvedAt, ResolutionNote | Tiền về sau khi đơn đã hủy, chờ đối soát |

## Trạng thái

- `OrderStatus`: `PendingPayment`, `PendingConfirmation`, `Confirmed`, `Shipping`, `Delivered`, `Cancelled`
- `PaymentStatus` (của đơn): `Unpaid`, `Paid`
- `PaymentMethod`: `Cod`, `VnPay`
- `PaymentAttemptStatus` (của từng lần VNPay): `Pending`, `Succeeded`, `Failed`, `Cancelled`, `Expired`
- `PaymentReconciliationStatus`: `PendingReview`, `Resolved`

Khi trả JSON, trạng thái đơn và thanh toán đổi sang `snake_case`, ví dụ `pending_confirmation`. `VnPay` thành `vnpay`.
Chi tiết ở [api-mua-hang-admin.md](api-mua-hang-admin.md).

## Quy tắc xóa

- Không xóa được danh mục, thương hiệu khi còn sản phẩm.
- Không xóa cứng sản phẩm hoặc biến thể đã có trong đơn hàng, chỉ ẩn bằng `IsActive = false`.
- Xóa sản phẩm chưa bán thì xóa luôn biến thể, ảnh, đánh giá và mục yêu thích.
- Không xóa được đợt flash sale hoặc dòng flash sale đã có đơn hàng.
