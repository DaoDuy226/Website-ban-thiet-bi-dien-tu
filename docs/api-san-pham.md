# API sản phẩm, so sánh, đánh giá, yêu thích

**Người làm back-end** Trương Sĩ Duy · **Dùng ở front-end** Đặng Đăng Khoa, Huỳnh Gia Phúc (admin ảnh)

Quy ước giống `docs/api-mua-hang-admin.md`: JSON `camelCase`, giá là số nguyên VND, phân trang từ `page=1`,
lỗi dạng `application/problem+json` có `code`, `detail` và `message` tiếng Việt (`detail` và `message` cùng nội dung). Ảnh luôn trả link đầy đủ.

## Danh sách endpoint

| Màn hình | Phương thức và đường dẫn | Quyền |
| --- | --- | --- |
| Menu, bộ lọc danh mục | `GET /api/categories` · `GET /api/categories/{slug}` | Ai cũng được |
| Bộ lọc hãng | `GET /api/brands?category={slug}` · `GET /api/brands/{slug}` | Ai cũng được |
| Trang danh mục, tìm kiếm | `GET /api/products?...` | Ai cũng được |
| Trang chi tiết | `GET /api/products/{slug}` · `GET /api/products/by-id/{id}` | Ai cũng được |
| Trang so sánh | `GET /api/products/compare?ids=1,2,3` | Ai cũng được |
| Đánh giá | `GET /api/products/{productId}/reviews` · `POST` cùng đường dẫn · `PUT`/`DELETE /api/reviews/{reviewId}` | Xem: ai cũng được · Viết: Customer |
| Yêu thích | `GET /api/wishlist` · `GET /api/wishlist/ids` · `POST /api/wishlist` · `DELETE /api/wishlist/{productId}` | Customer |
| Flash sale trang chủ | `GET /api/flash-sales/active` | Ai cũng được |
| Banner trang chủ | `GET /api/banners` | Ai cũng được |
| Chat tư vấn | `POST /api/chat`, xem [chatbox-gemini-setup.md](chatbox-gemini-setup.md) | Ai cũng được |
| Admin sản phẩm | `GET`/`POST /api/admin/products` · `GET`/`PUT`/`DELETE .../{id}` · `PATCH .../{id}/status` · `POST .../{id}/variants` · `PUT`/`DELETE .../{id}/variants/{variantId}` | Admin |
| Admin danh mục, thương hiệu | `GET`/`POST /api/admin/categories` · `GET`/`PUT`/`DELETE .../{id}`, tương tự với `/api/admin/brands` | Admin |
| Admin ảnh sản phẩm | `POST /api/admin/products/{id}/images` · `DELETE .../images/{imageId}` · `PUT .../images/{imageId}/thumbnail` · `POST /api/admin/uploads/images?folder=` | Admin |

## GET /api/products

Tham số giống URL trang danh mục (`buildCatalogSearchParams`), nên gọi được bằng `fetchCatalogFromApi(filters)` có sẵn:
`q, category, brands, minPrice, maxPrice, ram, storage, refreshRate, connectivity, inStock=1, sort, page, pageSize`.

```json
{
  "page": 1,
  "pageSize": 9,
  "totalCount": 14,
  "totalPages": 2,
  "items": [
    {
      "id": 1,
      "name": "Apple iPhone 16",
      "slug": "apple-iphone-16",
      "categorySlug": "dien-thoai",
      "categoryName": "Điện thoại",
      "brandSlug": "apple",
      "brandName": "Apple",
      "shortDescription": "Điện thoại Apple iPhone 16.",
      "thumbnailUrl": "https://localhost:7140/uploads/products/3f2c....jpg",
      "minPrice": 20990000,
      "maxDiscountPercent": 0,
      "inStock": true,
      "rating": 4.5,
      "reviewCount": 2,
      "soldCount": 3,
      "createdAt": "2026-12-07T17:15:03Z",
      "specifications": { "ram": "8 GB", "storage": "128/256 GB tùy biến thể" },
      "variants": [
        { "id": 1, "name": "128 GB", "sku": "APL-IP16-DEFAULT", "color": "Đen", "storage": "128 GB",
          "price": 20990000, "originalPrice": null, "stockQuantity": 10, "imageUrl": null,
          "flashSale": { "flashSaleId": 2, "salePrice": 18990000, "discountPercent": 10, "remaining": 5, "endsAt": "2026-12-24T15:00:00Z" } }
      ],
      "defaultVariant": { "id": 1, "name": "128 GB", "price": 20990000, "...": "..." },
      "flashSalePrice": 18990000,
      "flashSaleEndsAt": "2026-12-24T15:00:00Z"
    }
  ],
  "facets": {
    "categories": { "all": 14, "dien-thoai": 6, "laptop": 4 },
    "brands": { "apple": 5, "samsung": 3 }
  }
}
```

Lưu ý khi dùng:
- `startIndex = (page - 1) * pageSize + 1`, `endIndex = startIndex + items.length - 1` tự tính.
- `variants` chỉ gồm biến thể khớp bộ lọc; `defaultVariant` là biến thể rẻ nhất còn hàng trong số đó.
- `flashSale`, `flashSalePrice`, `flashSaleEndsAt` là `null` khi không có flash sale đang chạy. `remaining` là số suất còn mua được.
- API công khai trả `specifications` theo key chuẩn: `screen`, `refreshRate`, `chip`, `gpu`, `ram`, `storage`, `battery`, `camera`, `os`, `connectivity`, `waterResistance`, `weight`. Key tiếng Việt trong DB được tự đổi (`SpecCatalog`), key ngoài danh sách giữ nguyên.
- `sort` nhận `featured`, `price-asc`, `price-desc`, `newest`, `rating-desc`, `discount-desc`. `pageSize` mặc định 9, tối đa 100.
- `minPrice`/`maxPrice`, `price-asc`/`price-desc` và `discount-desc` tính theo **giá khách trả** (giá flash sale nếu biến thể đang có). `minPrice`, `maxDiscountPercent` trong kết quả vẫn là giá bán gốc, giá sale nằm ở `flashSalePrice`.
- `ram`, `storage`, `refreshRate`, `connectivity` so theo từng từ: `16 GB` khớp `8 GB / 16 GB DDR4`, `6 GB` không khớp `16 GB`, `Wi-Fi 6` không khớp `Wi-Fi 6E`. Biến thể có ghi RAM trong tên (`16 GB RAM / 512 GB SSD`) thì lọc RAM theo đúng biến thể đó.
- `q` nhiều từ thì mọi từ phải có mặt, không cần liền nhau.
- `page` vượt quá số trang thì API trả trang cuối.

## GET /api/products/{slug}

Như một item ở trên, thêm `categoryId`, `brandId`, `description`, `maxPrice`, `images: [{ id, url, sortOrder }]`,
`variants` là **tất cả** biến thể đang bán. Không có: `404 PRODUCT_NOT_FOUND`.
Nút "Thêm vào giỏ" gửi `variant.id` sang `POST /api/cart/items` của Nguyên.

### Số đo thật và màu (TrueScale / 3D)

`GET /api/products/{slug}`, `GET /api/products/by-id/{id}` và mỗi phần tử `products` của API so sánh có thêm:

```json
"dimensions": { "widthMm": 71.6, "heightMm": 147.6, "thicknessMm": 7.8, "weightG": 170, "screenInch": 6.1, "formFactor": "phone" },
"images": [ { "id": 1, "url": "https://...", "sortOrder": 0 } ],
"variants": [ { "id": 1, "color": "Đen", "colorHex": "#1F2020", "...": "..." } ]
```

- `dimensions` là `null` khi sản phẩm chưa đủ rộng, dài, dày. `weightG`, `screenInch`, `formFactor` có thể là `null` riêng lẻ.
- `heightMm` là cạnh dài của điện thoại, máy tính bảng, đồng hồ; với laptop là chiều sâu. `formFactor`: `phone | laptop | tablet | watch | accessory`.
- `images` xếp sẵn theo `sortOrder`. `colorHex` là mã gần đúng, `null` khi biến thể không có màu hoặc tên màu lạ. Danh sách `GET /api/products` cũng có `colorHex`.
- Các key số đo không nằm trong `specifications`.

## GET /api/products/compare?ids=1,2,3

2–4 sản phẩm, sai số lượng: `400 COMPARE_INVALID_IDS`; id không tồn tại: `404 PRODUCT_NOT_FOUND`.

```json
{
  "products": [ { "id": 1, "name": "Apple iPhone 16", "minPrice": 20990000, "...": "..." }, { "id": 3, "...": "..." } ],
  "rows": [
    { "key": "brand", "label": "Thương hiệu", "values": ["Apple", "Samsung"], "isDifferent": true },
    { "key": "ram", "label": "RAM", "values": ["8 GB", "12 GB"], "isDifferent": true },
    { "key": "os", "label": "Hệ điều hành", "values": ["iOS", null], "isDifferent": true },
    { "key": "dimensions", "label": "Kích thước (D × R × dày)", "values": ["147,6 × 71,6 × 7,8 mm", "163 × 77,6 × 8,25 mm"], "isDifferent": true },
    { "key": "weight", "label": "Trọng lượng", "values": ["170 g", "227 g"], "isDifferent": true }
  ],
  "sameCategory": true
}
```

## Đánh giá

`GET /api/products/{productId}/reviews?page=1&pageSize=10&rating=5`

```json
{
  "page": 1, "pageSize": 10, "totalCount": 2, "totalPages": 1,
  "summary": { "average": 4.5, "count": 2, "distribution": { "1": 0, "2": 0, "3": 0, "4": 1, "5": 1 } },
  "items": [ { "id": 7, "productId": 1, "rating": 5, "comment": "Máy đẹp", "userName": "Nguyễn Văn A",
               "createdAt": "2026-12-16T03:00:00Z", "updatedAt": null, "isMine": false } ],
  "canReview": true,
  "myReview": null
}
```

Gửi token (nếu có) để nhận `isMine`, `canReview`, `myReview`.
`POST` body `{ "rating": 5, "comment": "..." }` → `201` + đánh giá. Lỗi: `409 REVIEW_EXISTS`, `403 PURCHASE_REQUIRED`
(chưa nhận hàng, tắt được bằng cấu hình `Reviews:RequireDeliveredOrder`), `400 VALIDATION_ERROR` (sao ngoài 1–5).

## Yêu thích

`GET /api/wishlist` → `[{ productId, name, slug, thumbnailUrl, brandName, minPrice, maxDiscountPercent, inStock, rating, reviewCount, addedAt }]`
`GET /api/wishlist/ids` → `[5, 1, 3]` · `POST /api/wishlist` body `{ "productId": 5 }` → mảng id mới ·
`DELETE /api/wishlist/5` → `204`. Chưa đăng nhập: `401 AUTH_REQUIRED`.

## Admin: ảnh sản phẩm

`POST /api/admin/products/{id}/images`, `multipart/form-data`, trường `files` (1–10 ảnh, ≤ 5 MB, JPG/PNG/WEBP):

```js
const form = new FormData()
for (const file of fileInput.files) form.append('files', file)
// Đặt undefined để trình duyệt tự thêm boundary. Ghi thẳng 'multipart/form-data' thì API không đọc được file.
await apiClient.post(`/admin/products/${id}/images`, form, { headers: { 'Content-Type': undefined } })
```

Trả `201` + gallery `[{ id, url, sortOrder }]`. Ảnh lẻ (logo, ảnh biến thể): `POST /api/admin/uploads/images?folder=brands|variants|banners|misc`,
trường `file`, trả `{ path, url }`: gửi `path` khi lưu vào `logoUrl` / `imageUrl`. Lỗi ảnh: `400 INVALID_IMAGE`.
`logoUrl` / `thumbnailUrl` / `imageUrl` chỉ nhận `path` vừa upload (file phải còn trên server) hoặc link `http(s)://`, sai thì `400 VALIDATION_ERROR`.
Ảnh cũ chỉ bị xóa khi không còn sản phẩm, biến thể, hãng, banner hay đơn hàng nào dùng.

## Flash sale và banner

`GET /api/flash-sales/active` → `{ serverTime, running, upcoming }`. `running` là các đợt đang chạy, `upcoming` tối đa 3 đợt sắp tới.
Mỗi đợt có `{ id, name, startsAt, endsAt, items }`, mỗi item có `productId, productName, productSlug, imageUrl, variantId, variantName, sku,
originalPrice, salePrice, discountPercent, quantity, soldCount, remaining, stockQuantity`. Đếm ngược theo `serverTime` để không phụ thuộc đồng hồ máy khách.

`GET /api/banners` → `[{ id, title, subtitle, imageUrl, linkUrl, sortOrder }]`, chỉ gồm banner đang bật và trong thời gian hiển thị.

Admin và Marketing quản lý ở `/api/admin/flash-sales` và `/api/admin/banners`:

| Thao tác | Đường dẫn |
| --- | --- |
| Danh sách, tạo đợt flash sale | `GET`/`POST /api/admin/flash-sales` |
| Xem, sửa, xóa đợt | `GET`/`PUT`/`DELETE /api/admin/flash-sales/{id}` |
| Bật, tắt đợt | `PUT /api/admin/flash-sales/{id}/active` |
| Thêm, sửa, xóa biến thể trong đợt | `POST .../{id}/items` · `PUT`/`DELETE .../{id}/items/{itemId}` |
| Danh sách, tạo banner | `GET`/`POST /api/admin/banners` |
| Xem, sửa, xóa banner | `GET`/`PUT`/`DELETE /api/admin/banners/{id}` |
| Bật, tắt banner | `PATCH /api/admin/banners/{id}/active` |
| Sắp xếp banner (gửi id của tất cả banner) | `PUT /api/admin/banners/order` |
| Upload ảnh banner (trường `file`) | `POST /api/admin/banners/image` |

Thời gian gửi lên dạng ISO 8601 có múi giờ, ví dụ `"2026-12-24T20:00:00+07:00"`.

## Admin: sản phẩm, danh mục, thương hiệu

`GET /api/admin/products?q=&categoryId=&brandId=&isActive=&page=1&pageSize=20` trả cả sản phẩm đang ẩn. `q` tìm theo tên, slug hoặc SKU.
Body tạo sản phẩm (sửa thì bỏ `variants`, biến thể sửa ở API riêng):

```json
{
  "name": "iPhone 16", "slug": null, "categoryId": 1, "brandId": 1,
  "shortDescription": "...", "description": "...", "specifications": { "RAM": "8 GB" },
  "thumbnailUrl": null, "isActive": true,
  "variants": [ { "name": "128 GB", "sku": "APL-IP16-128", "color": "Đen", "storage": "128 GB",
                  "price": 20990000, "originalPrice": null, "stockQuantity": 10, "imageUrl": null, "isActive": true } ]
}
```

Số đo gửi trong `dimensions` (cả khi thêm và sửa), chi tiết admin cũng trả về trường này:
`"dimensions": { "widthMm": 71.6, "heightMm": 147.6, "thicknessMm": 7.8, "weightG": 170, "screenInch": 6.1, "formFactor": "phone" }`.
Bắt buộc `widthMm`, `heightMm`, `thicknessMm`, lớn hơn 0 và tối đa 1000 mm; sai thì `400 VALIDATION_ERROR` với key như `dimensions.widthMm`.
Khi sửa: không gửi `dimensions` thì giữ số đo cũ, gửi `null` thì xóa.

Bỏ trống `slug` thì API tự tạo từ tên. Lỗi `409`: `SLUG_TAKEN`, `SKU_TAKEN`, `PRODUCT_HAS_ORDERS` và `VARIANT_HAS_ORDERS` (đã có đơn thì chỉ ẩn được),
`LAST_VARIANT` (sản phẩm phải còn ít nhất một biến thể), `CATEGORY_IN_USE`, `CATEGORY_HAS_CHILDREN`, `BRAND_IN_USE`,
`PRODUCT_CHANGED` (người khác vừa sửa, tải lại trang), `PRICE_BELOW_FLASH_SALE` (giá bán mới không cao hơn giá sale của đợt đang bật; sửa giá sale hoặc tắt đợt trước).
`503` `PRODUCT_BUSY`, `CATEGORY_BUSY`: người khác đang lưu, thử lại sau. Giá bán, giá gốc và giá sale tối đa 100 tỷ đồng.
