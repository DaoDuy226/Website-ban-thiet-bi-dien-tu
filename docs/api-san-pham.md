# API sản phẩm, so sánh, đánh giá, yêu thích

**Người làm back-end** Trương Sĩ Duy · **Dùng ở front-end** Đặng Đăng Khoa, Huỳnh Gia Phúc (admin ảnh)

Quy ước giống `docs/api-mua-hang-admin.md`: JSON `camelCase`, giá là số nguyên VND, phân trang từ `page=1`,
lỗi dạng `application/problem+json` có `code` và `message` tiếng Việt. Ảnh luôn trả link đầy đủ.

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
      "specifications": { "RAM": "8 GB", "Bộ nhớ trong": "128/256 GB tùy biến thể" },
      "variants": [
        { "id": 1, "name": "128 GB", "sku": "APL-IP16-DEFAULT", "color": "Đen", "storage": "128 GB",
          "price": 20990000, "originalPrice": null, "stockQuantity": 10, "imageUrl": null }
      ],
      "defaultVariant": { "id": 1, "name": "128 GB", "price": 20990000, "...": "..." }
    }
  ],
  "facets": {
    "categories": { "all": 14, "dien-thoai": 6, "laptop": 4 },
    "brands": { "apple": 5, "samsung": 3 }
  }
}
```

Khác dữ liệu giả hiện tại:
- `totalCount` thay cho `totalItems`. `startIndex = (page - 1) * pageSize + 1`, `endIndex = startIndex + items.length - 1` tự tính.
- `variants` chỉ gồm biến thể khớp bộ lọc; `defaultVariant` là biến thể rẻ nhất còn hàng trong số đó.
- Chưa có `isFeatured`, `badge`, `colorHex`. Key trong `specifications` theo dữ liệu seed (tiếng Việt), nhóm cần chốt.
- `page` vượt quá số trang thì API trả trang cuối.

## GET /api/products/{slug}

Như một item ở trên, thêm `categoryId`, `brandId`, `description`, `maxPrice`, `images: [{ id, url, sortOrder }]`,
`variants` là **tất cả** biến thể đang bán. Không có: `404 PRODUCT_NOT_FOUND`.
Nút "Thêm vào giỏ" gửi `variant.id` sang `POST /api/cart/items` của Nguyên.

## GET /api/products/compare?ids=1,2,3

2–4 sản phẩm, sai số lượng: `400 COMPARE_INVALID_IDS`; id không tồn tại: `404 PRODUCT_NOT_FOUND`.

```json
{
  "products": [ { "id": 1, "name": "Apple iPhone 16", "minPrice": 20990000, "...": "..." }, { "id": 3, "...": "..." } ],
  "rows": [
    { "key": "Thương hiệu", "values": ["Apple", "Samsung"], "isDifferent": true },
    { "key": "RAM", "values": ["8 GB", "12 GB"], "isDifferent": true },
    { "key": "Hệ điều hành", "values": ["iOS", null], "isDifferent": true }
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
(chưa nhận hàng), `400 VALIDATION_ERROR` (sao ngoài 1–5).

## Yêu thích

`GET /api/wishlist` → `[{ productId, name, slug, thumbnailUrl, brandName, minPrice, maxDiscountPercent, inStock, rating, reviewCount, addedAt }]`
`GET /api/wishlist/ids` → `[5, 1, 3]` · `POST /api/wishlist` body `{ "productId": 5 }` → mảng id mới ·
`DELETE /api/wishlist/5` → `204`. Chưa đăng nhập: `401 AUTH_REQUIRED`.

## Admin: ảnh sản phẩm

`POST /api/admin/products/{id}/images`, `multipart/form-data`, trường `files` (1–10 ảnh, ≤ 5 MB, JPG/PNG/WEBP):

```js
const form = new FormData()
for (const file of fileInput.files) form.append('files', file)
await apiClient.post(`/admin/products/${id}/images`, form, { headers: { 'Content-Type': 'multipart/form-data' } })
```

Trả `201` + gallery `[{ id, url, sortOrder }]`. Ảnh lẻ (logo, ảnh biến thể): `POST /api/admin/uploads/images?folder=brands|variants|banners|misc`,
trường `file`, trả `{ path, url }`: gửi `path` khi lưu vào `logoUrl` / `imageUrl`. Lỗi ảnh: `400 INVALID_IMAGE`.
`logoUrl` / `thumbnailUrl` / `imageUrl` chỉ nhận `path` vừa upload (file phải còn trên server) hoặc link `http(s)://`, sai thì `400 VALIDATION_ERROR`.
Ảnh cũ chỉ bị xóa khi không còn sản phẩm, biến thể, hãng, banner hay đơn hàng nào dùng.
