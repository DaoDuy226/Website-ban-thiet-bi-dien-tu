# API mua hàng và quản trị đơn hàng

**Trạng thái** Đã triển khai: giỏ hàng, mã giảm giá, đơn COD và VNPay sandbox, khách hủy đơn, quản lý đơn, dashboard, quản lý mã giảm giá

**Người soạn** Lê Huỳnh Thanh Phương · Front-end mua hàng và admin

Tài liệu mô tả API đang chạy trên `develop`. Khi đổi API thì sửa tài liệu này trong cùng pull request.

| Phần | Người phụ trách |
| --- | --- |
| Giỏ, xác nhận đơn, lịch sử, mã giảm giá và VNPay | Nguyễn Trường Nguyên |
| Quản lý đơn, chuyển trạng thái, doanh thu và sản phẩm bán chạy | Nguyễn Đào Duy |
| ID biến thể từ trang chi tiết và nút thêm vào giỏ | Đặng Đăng Khoa, Trương Sĩ Duy và Nguyễn Trường Nguyên |
| JWT, giao diện đăng nhập và chuyển hướng khi hết phiên | Huỳnh Gia Phúc và Nguyễn Đào Duy |

## Quy ước chung

- URL dưới đây tương đối với địa chỉ Web API của nhóm. Dữ liệu JSON dùng `camelCase` và trả trực tiếp đối tượng hoặc danh sách có phân trang.
- Gửi `Authorization: Bearer <token>`. Các API mua hàng dùng vai trò `Customer` và lấy người mua từ token. Các API tại `/api/admin` yêu cầu vai trò `Admin`, riêng mã giảm giá, thống kê khuyến mãi, banner và flash sale cho cả `Marketing`. Người mua truy cập đơn, giỏ và giao dịch thuộc tài khoản của mình.
- ID trong mẫu là số nguyên dương. `productId` xác định sản phẩm, `variantId` xác định màu hoặc cấu hình cụ thể, `itemId` xác định một dòng trong giỏ. Giao diện dùng `orderId` để gọi API và dùng `orderNumber` để hiển thị mã đơn.
- Giá là số nguyên VND. `lineTotal = unitPrice × quantity`. `subtotal` là tổng các dòng, `totalAmount = subtotal − discountAmount + shippingFee`. Back-end tính các khoản dùng để đặt đơn và thanh toán. Giá và tên hiển thị của dòng đơn được lưu theo thời điểm đặt.
- Mốc thời gian trả về dưới dạng ISO 8601 có múi giờ. Bộ lọc thống kê dùng ngày lịch Việt Nam theo `Asia/Ho_Chi_Minh`.
- Phân trang bắt đầu từ `page=1`, tối đa `pageSize=100`. Mặc định `pageSize` là 10 với lịch sử đơn của khách và 20 với danh sách của admin. Danh sách đơn sắp xếp theo `createdAt` giảm dần, rồi `orderId` giảm dần. `totalCount` là tổng sau khi lọc và trước khi phân trang.

## Danh sách endpoint

| Màn hình / thao tác | Phương thức và đường dẫn | Dữ liệu gửi | Kết quả thành công |
| --- | --- | --- | --- |
| Mở giỏ | `GET /api/cart` | Token Customer | `200` · Giỏ hiện tại |
| Thêm sản phẩm | `POST /api/cart/items` | `variantId`, `quantity` | `200` · Giỏ đã cập nhật |
| Đổi số lượng | `PATCH /api/cart/items/{itemId}` | ID dòng, `quantity` mới | `200` · Giỏ đã cập nhật |
| Xóa sản phẩm | `DELETE /api/cart/items/{itemId}` | ID dòng | `200` · Giỏ đã cập nhật |
| Xem tổng tiền, áp dụng hoặc bỏ mã | `POST /api/checkout/preview` | `cartVersion`, `couponCode` | `200` · Báo giá xem trước |
| Tạo đơn COD hoặc VNPay | `POST /api/orders` | Địa chỉ giao hàng, `paymentMethod`, items và thông tin đối chiếu báo giá | `201` · Chi tiết đơn mới, `200` · Đơn đã tạo trước đó với cùng khóa |
| Lịch sử đơn | `GET /api/orders` | `page`, `pageSize` | `200` · Danh sách đơn của khách |
| Chi tiết đơn của khách | `GET /api/orders/{orderId}` | ID đơn | `200` · Chi tiết đơn |
| Khách hủy đơn COD | `POST /api/orders/{orderId}/cancel` | ID đơn, không có body | `200` · Chi tiết đơn đã hủy |
| Lấy lại link VNPay | `POST /api/orders` với `Idempotency-Key` cũ | Nội dung đơn như lần đầu | `200` · Chi tiết đơn kèm `paymentUrl` |
| Kiểm tra kết quả VNPay | `GET /api/payments/vnpay/return` | Toàn bộ tham số VNPay gửi về | `200` · `orderId`, `orderNumber`, `paymentStatus` |
| VNPay báo kết quả cho server | `GET /api/payments/vnpay/ipn` | VNPay tự gọi | `200` · `RspCode`, `Message` |
| Danh sách đơn admin | `GET /api/admin/orders` | Bộ lọc và phân trang | `200` · Danh sách đơn quản trị |
| Chi tiết đơn admin | `GET /api/admin/orders/{orderId}` | ID đơn | `200` · Chi tiết đơn |
| Cập nhật trạng thái đơn | `PATCH /api/admin/orders/{orderId}/status` | Trạng thái hiện tại và trạng thái đích | `200` · Chi tiết đơn đã cập nhật |
| Dashboard | `GET /api/admin/dashboard` | `from`, `to`, `top` | `200` · Tổng hợp, doanh thu theo ngày và sản phẩm bán chạy |
| Quản lý mã giảm giá | `GET`/`POST /api/admin/coupons` · `GET`/`PUT`/`DELETE .../{id}` · `PATCH .../{id}/status` | Thông tin mã, xem mục 7 | Danh sách, chi tiết mã |
| Thống kê khuyến mãi | `GET /api/admin/promotions/stats` | `from`, `to` | `200` · Số liệu theo mã giảm giá và đợt flash sale |

## 1. Giỏ hàng

`GET /api/cart` trả snapshot giỏ hiện tại. Ba thao tác thêm, sửa và xóa cũng trả cùng cấu trúc để React cập nhật mỗi lần gọi. Đây là ví dụ giỏ sau khi thêm hai máy của cùng biến thể.

```json
{
  "cartVersion": "cart-7",
  "currency": "VND",
  "items": [
    {
      "itemId": 41,
      "productId": 12,
      "variantId": 35,
      "productName": "Điện thoại mẫu A",
      "variantName": "Đen · 128 GB",
      "imageUrl": "https://example.com/images/dien-thoai-mau-a.jpg",
      "unitPrice": 5500000,
      "quantity": 2,
      "availableQuantity": 5,
      "lineTotal": 11000000
    }
  ],
  "totalQuantity": 2,
  "subtotal": 11000000
}
```

Thêm bằng `POST /api/cart/items`. Nếu biến thể đã có, cộng số lượng vào đúng dòng sau khi kiểm tra tồn kho.

```json
{
  "variantId": 35,
  "quantity": 2
}
```

Đổi số lượng bằng `PATCH /api/cart/items/41`. `quantity` là số lượng cuối cùng, tối thiểu 1. Khi người dùng chọn xóa, gọi `DELETE /api/cart/items/41`, không có body.

```json
{
  "quantity": 3
}
```

Giỏ trống trả `items: []`, `totalQuantity: 0`, `subtotal: 0` và một `cartVersion` hợp lệ. `cartVersion` là chuỗi phiên bản do API cấp, thay đổi khi nội dung giỏ thay đổi. React giữ nguyên giá trị chuỗi và gửi lại lúc xem trước hoặc đặt hàng. Khi gặp `INSUFFICIENT_STOCK`, giao diện giữ snapshot trước đó và hiện số lượng tối đa từ lỗi nếu có. Nếu sản phẩm vừa hết bán, khách vẫn có thể xóa dòng đó khỏi giỏ.

## 2. Xem trước đơn và mã giảm giá

`POST /api/checkout/preview` nhận phiên bản giỏ và một mã tùy chọn. Gửi `couponCode: null` khi vào trang lần đầu hoặc bấm bỏ mã. Back-end kiểm tra điều kiện mã và tính lại tiền từ giỏ hiện tại. Xem trước không làm thay đổi `UsedCount` và không giữ chỗ coupon; coupon có thể hết lượt trước khi tạo đơn. Hiện `shippingFee` bằng 0.

**Dữ liệu gửi**

```json
{
  "cartVersion": "cart-7",
  "couponCode": "GIAM100K"
}
```

**Kết quả**

```json
{
  "cartVersion": "cart-7",
  "currency": "VND",
  "couponCode": "GIAM100K",
  "subtotal": 11000000,
  "discountAmount": 100000,
  "shippingFee": 0,
  "totalAmount": 10900000
}
```

Giao diện hiển thị mã đã áp dụng và tổng tiền do API trả. Mã sai, hết hạn, chưa tới thời gian áp dụng, bị tắt, hết lượt hoặc không đủ điều kiện trả `409 COUPON_UNAVAILABLE`. Khách có thể nhập mã khác hoặc quay lại báo giá không mã. Back-end kiểm tra lại giá, mã, phí và tồn kho trước khi tạo đơn vì các giá trị này có thể thay đổi sau khi khách xem trước.

## 3. Tạo đơn và xem lại đơn

### Tạo đơn

`POST /api/orders` tạo đơn COD (`paymentMethod: "cod"` hoặc bỏ trống) hoặc VNPay (`"vnpay"`, xem mục 4). Gửi header `Idempotency-Key` chứa UUID mới cho mỗi lần xác nhận. Nếu cần gửi lại cùng yêu cầu sau lỗi mạng, dùng lại khóa và payload nghiệp vụ cũ để truy hồi đơn đã tạo mà không tạo thêm đơn hoặc tiêu thụ lượt coupon lần nữa. `cartVersion` là precondition kiểm tra trạng thái giỏ, không phải payload nghiệp vụ để xác định replay. Vì vậy replay cùng key và cùng payload nghiệp vụ vẫn trả order đã tạo dù cartVersion đã thay đổi sau lần tạo đầu. `paymentMethod`, `couponCode`, `expectedTotalAmount`, `shippingAddress`, `note` và `items` phải khớp; thay đổi một trong các trường này với cùng key trả `409 IDEMPOTENCY_CONFLICT`.

**Dữ liệu gửi**

```json
{
  "cartVersion": "cart-7",
  "paymentMethod": "cod",
  "shippingAddress": {
    "recipientName": "Khách hàng mẫu",
    "phone": "0900000000",
    "addressLine": "10 Đường Mẫu, Phường Mẫu, TP. Hồ Chí Minh"
  },
  "note": null,
  "items": [
    {
      "variantId": 35,
      "quantity": 2
    }
  ],
  "couponCode": "GIAM100K",
  "expectedTotalAmount": 10900000
}
```

`shippingAddress` và `items` giữ contract hiện tại. Mọi request `POST /api/orders` đều bắt buộc gửi kèm `cartVersion` (chuỗi không rỗng) và `expectedTotalAmount` (`>= 0`); `couponCode` tùy chọn, nhận chuỗi hoặc `null`. Backend so sánh version và tổng tiền với dữ liệu tính lại từ database, không tin tổng tiền client. Version không khớp trả `409 CART_CHANGED`; tổng tiền thay đổi trả `409 CHECKOUT_CHANGED`; coupon không khả dụng trả `409 COUPON_UNAVAILABLE`. Lượt coupon chỉ được tăng cùng transaction tạo đơn.

**Chi tiết đơn mẫu trả về khi tạo COD**

```json
{
  "orderId": 501,
  "orderNumber": "DH000501",
  "createdAt": "2026-12-06T03:15:00Z",
  "orderStatus": "pending_confirmation",
  "paymentMethod": "cod",
  "paymentStatus": "unpaid",
  "couponCode": "GIAM100K",
  "currency": "VND",
  "shippingAddress": {
    "recipientName": "Khách hàng mẫu",
    "phone": "0900000000",
    "addressLine": "10 Đường Mẫu, Phường Mẫu, TP. Hồ Chí Minh"
  },
  "note": null,
  "items": [
    {
      "productId": 12,
      "variantId": 35,
      "productName": "Điện thoại mẫu A",
      "variantName": "Đen · 128 GB",
      "imageUrl": "https://example.com/images/dien-thoai-mau-a.jpg",
      "unitPrice": 5500000,
      "quantity": 2,
      "lineTotal": 11000000
    }
  ],
  "subtotal": 11000000,
  "discountAmount": 100000,
  "shippingFee": 0,
  "totalAmount": 10900000,
  "paymentUrl": null,
  "txnRef": null,
  "paymentExpiresAt": null
}
```

Đơn COD mới có `orderStatus=pending_confirmation` và `paymentStatus=unpaid`. Giao diện hiển thị mã đơn và liên kết xem chi tiết sau khi tạo thành công. Sau khi tạo đơn, gọi lại API giỏ để cập nhật giao diện.

### Lịch sử và chi tiết

`GET /api/orders?page=1&pageSize=10` lấy đơn của người đang đăng nhập. Danh sách trống vẫn trả `200` với `items: []` và `totalCount: 0`.

```json
{
  "page": 1,
  "pageSize": 10,
  "totalCount": 1,
  "totalPages": 1,
  "items": [
    {
      "orderId": 501,
      "orderNumber": "DH000501",
      "createdAt": "2026-12-06T03:15:00Z",
      "orderStatus": "pending_confirmation",
      "paymentMethod": "cod",
      "paymentStatus": "unpaid",
      "totalAmount": 10900000,
      "currency": "VND",
      "itemCount": 1
    }
  ]
}
```

`GET /api/orders/501` trả cấu trúc chi tiết như khi tạo đơn, với trạng thái mới nhất đã lưu. ID không tồn tại hoặc thuộc khách khác trả `404 ORDER_NOT_FOUND`.

### Khách hủy đơn

`POST /api/orders/501/cancel` hủy đơn COD đang `pending_confirmation` và chưa thanh toán. API trả hàng về kho, trả suất flash sale và lượt mã giảm giá, rồi trả chi tiết đơn với `orderStatus=cancelled`. Đơn không đủ điều kiện trả `409 ORDER_CANNOT_BE_CANCELLED`.

## 4. Thanh toán VNPay sandbox

1. Giao diện gọi `POST /api/orders` với `paymentMethod: "vnpay"`. Đơn mới có `orderStatus=pending_payment`, `paymentStatus=unpaid`, kèm `paymentUrl`, `txnRef` và `paymentExpiresAt`. Back-end chưa cấu hình VNPay thì trả `503 VNPAY_NOT_CONFIGURED`.
2. Giao diện chuyển khách sang `paymentUrl`.
3. VNPay gọi `GET /api/payments/vnpay/ipn` để báo kết quả cho server. Đây là nơi duy nhất cập nhật đơn sang `paid` và `pending_confirmation`. Thông báo lặp lại không ghi nhận tiền hai lần.
4. VNPay đưa trình duyệt về `/payments/vnpay/return` của front-end. Trang này chuyển nguyên các tham số sang `GET /api/payments/vnpay/return`. API kiểm tra chữ ký và trả trạng thái hiện tại của đơn, không tự ghi nhận thanh toán:

```json
{ "orderId": 502, "orderNumber": "DH000502", "paymentStatus": "paid" }
```

Nếu `paymentStatus` còn `unpaid` thì có thể IPN chưa tới, giao diện cho khách kiểm tra lại. Lỗi của API này: `INVALID_CALLBACK`, `INVALID_SIGNATURE`, `PAYMENT_NOT_FOUND`, `AMOUNT_MISMATCH`, `VNPAY_NOT_CONFIGURED`.

**Thanh toán lại.** Khách có 15 phút tính từ lần thanh toán đầu tiên. Trong thời gian đó, gửi lại `POST /api/orders` với đúng `Idempotency-Key`, nội dung nghiệp vụ cũ (`shippingAddress`, `note`, `items`, `paymentMethod`, `couponCode`, `expectedTotalAmount`) và `cartVersion` không rỗng (ví dụ `"retry"`): link còn hạn thì API trả lại link đó, lần trước thất bại hoặc khách bấm hủy ở VNPay thì API tạo link mới. Hết 15 phút trả `409 PAYMENT_RETRY_UNAVAILABLE`.

**Hết hạn.** Mỗi phút server quét một lần, tự hủy đơn VNPay quá 15 phút chưa trả tiền và trả lại tồn kho, suất flash sale, lượt mã giảm giá. Tiền về sau khi đơn đã hủy, hoặc khách trả hai lần, được ghi vào bảng đối soát để xử lý tay (xem [database.md](database.md)).

Trạng thái từng lần thanh toán lưu trong database gồm `pending`, `succeeded`, `failed`, `cancelled`, `expired`. API chỉ trả trạng thái thanh toán của đơn: `unpaid` hoặc `paid`.

## 5. Admin quản lý đơn

### Danh sách và chi tiết

Ví dụ bộ lọc dùng `GET /api/admin/orders?page=1&pageSize=20&orderStatus=pending_confirmation&paymentStatus=unpaid&q=DH0005`.

- `orderStatus`, `paymentStatus`, `q` đều tùy chọn. `q` tìm theo mã đơn.
- Dữ liệu dùng cùng cấu trúc phân trang của lịch sử đơn, thêm `recipientName` trên mỗi dòng danh sách cho admin.
- `GET /api/admin/orders/501` trả chi tiết đơn, gồm giá lúc mua, thông tin giao hàng, phương thức và hai trạng thái, thêm `customerEmail`, `updatedAt` và `paidAt`. Giao diện hiển thị trạng thái đơn và trạng thái thanh toán ở hai cột riêng.

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "items": [
    {
      "orderId": 501,
      "orderNumber": "DH000501",
      "createdAt": "2026-12-06T03:15:00Z",
      "orderStatus": "pending_confirmation",
      "paymentMethod": "cod",
      "paymentStatus": "unpaid",
      "totalAmount": 10930000,
      "currency": "VND",
      "recipientName": "Khách hàng mẫu"
    }
  ]
}
```

### Cập nhật trạng thái

`PATCH /api/admin/orders/501/status` dùng trạng thái đang hiển thị để tránh cập nhật dựa trên dữ liệu cũ. Ví dụ xác nhận đơn COD mới.

```json
{
  "expectedOrderStatus": "pending_confirmation",
  "orderStatus": "confirmed"
}
```

Kết quả `200` trả chi tiết như `GET /api/admin/orders/501`, với `orderStatus=confirmed`. Nếu trạng thái đã thay đổi do người khác xử lý, API trả `409 ORDER_STATUS_CONFLICT` và giao diện tải lại đơn.

| Trạng thái hiện tại | Trạng thái tiếp theo |
| --- | --- |
| `pending_payment` | `pending_confirmation` khi back-end xác nhận VNPay, hoặc `cancelled` khi quá 15 phút chưa trả tiền. Admin không đổi tay trạng thái này. |
| `pending_confirmation` | Admin chuyển sang `confirmed`, hoặc `cancelled` nếu đơn chưa thanh toán. |
| `confirmed` | Admin chuyển sang `shipping`, hoặc `cancelled` nếu đơn chưa thanh toán. |
| `shipping` | Admin chuyển sang `delivered`. Xác nhận giao COD thành công đồng thời xác nhận đã thu tiền, đặt `paymentStatus=paid` và `paidAt`. |
| `delivered`, `cancelled` | Trạng thái kết thúc. |

Admin chỉ hủy được đơn chưa thanh toán và chưa giao. Hủy đơn đã thanh toán và hoàn tiền VNPay chưa được hỗ trợ. Chuyển sai quy tắc trả `409 INVALID_STATUS_TRANSITION`. Back-end kiểm tra mọi chuyển trạng thái. Giao diện chỉ hiện những hành động phù hợp với trạng thái và phương thức thanh toán đang hiển thị.

## 6. Dashboard admin

`GET /api/admin/dashboard?from=2026-12-06&to=2026-12-07&top=5`. `from` và `to` là ngày dạng `YYYY-MM-DD`, bắt buộc, lấy cả hai ngày theo giờ Việt Nam. `top` mặc định 5, chấp nhận từ 1 đến 20. Giao diện có thể đổi khoảng thời gian và gọi lại API.

Khoảng ngày tối đa 366 ngày.

**Cách tính chỉ số**

- `orderCount` đếm tất cả đơn tạo trong khoảng ngày theo `createdAt`. `paidOrderCount` đếm các đơn ghi nhận đã trả trong khoảng ngày theo `paidAt` và chưa hủy.
- `revenue` là tổng tiền hàng sau giảm giá, tức `totalAmount − shippingFee`, của các đơn được tính trong `paidOrderCount`.
- `revenueByDay` có một dòng cho mỗi ngày, kể cả ngày doanh thu bằng 0, sắp xếp tăng dần. Tổng doanh thu theo ngày bằng `revenue`.
- `topProducts` cộng số lượng đã bán từ các dòng đơn thuộc `paidOrderCount`, gộp các biến thể theo `productId`. Sắp xếp theo `quantitySold` giảm dần, dùng `productId` tăng dần khi bằng nhau.

**Kết quả trên bộ dữ liệu một đơn COD giao thành công ngày 06/12**

```json
{
  "from": "2026-12-06",
  "to": "2026-12-07",
  "timeZone": "Asia/Ho_Chi_Minh",
  "currency": "VND",
  "orderCount": 1,
  "paidOrderCount": 1,
  "revenue": 10900000,
  "revenueByDay": [
    {
      "date": "2026-12-06",
      "revenue": 10900000
    },
    {
      "date": "2026-12-07",
      "revenue": 0
    }
  ],
  "topProducts": [
    {
      "productId": 12,
      "productName": "Điện thoại mẫu A",
      "imageUrl": "https://example.com/images/dien-thoai-mau-a.jpg",
      "quantitySold": 2
    }
  ]
}
```

Nếu không có dữ liệu, các số tổng là 0, `topProducts` là mảng rỗng và các ngày trong biểu đồ có doanh thu 0. Số `paidOrderCount` có thể lớn hơn `orderCount` nếu khách thanh toán trong khoảng lọc cho đơn đã tạo trước đó.

## 7. Mã giảm giá và thống kê khuyến mãi

Admin và Marketing dùng được các API này. Body tạo hoặc sửa mã:

```json
{
  "code": "GIAM100K",
  "description": "Giảm 100.000đ cho đơn từ 1 triệu",
  "discountType": "fixedAmount",
  "discountValue": 100000,
  "maxDiscountAmount": null,
  "minOrderAmount": 1000000,
  "startsAt": "2026-12-01T00:00:00Z",
  "endsAt": "2026-12-31T17:00:00Z",
  "usageLimit": 100,
  "isActive": true
}
```

- `discountType` nhận `fixedAmount` (số tiền VND) hoặc `percent` (1 đến 100). Bắt buộc gửi `code`, `discountType`, `discountValue`, `minOrderAmount`, `startsAt`, `endsAt`, `isActive`; thiếu trường nào thì trả `400` và ghi rõ trường đó. `maxDiscountAmount` và `usageLimit` là `null` hoặc không gửi nghĩa là không giới hạn. Thời gian không ghi múi giờ được hiểu là UTC.
- `GET /api/admin/coupons` nhận `page`, `pageSize`, `search`, `isActive`, `validity` (`upcoming`, `active`, `expired`). Bật, tắt mã bằng `PATCH .../{id}/status` với `{ "isActive": false }`.
- `GET /api/admin/coupons/statistics` và `GET /api/admin/coupons/{id}/statistics` tính ngày theo UTC.
- `GET /api/admin/promotions/stats?from=2026-12-01&to=2026-12-31` tính ngày theo giờ Việt Nam, trả `coupons: [{ code, orderCount, totalDiscount, revenue }]` và `flashSales: [{ flashSaleId, name, quantitySold, revenue }]`, không tính đơn đã hủy.
- Lỗi `409`: `COUPON_CODE_TAKEN`, `COUPON_IN_USE`, `COUPON_USAGE_LIMIT_CONFLICT`.

## 8. Phản hồi lỗi giao diện cần xử lý

Lỗi trả về dạng `application/problem+json`. `code` để React chọn thông báo, `detail` và `message` là cùng một câu thông báo nên đọc trường nào cũng được. Lỗi nhập liệu có thể thêm `errors` ánh xạ từ tên trường JSON sang mảng thông báo. [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457.html)

```json
{
  "title": "Conflict",
  "status": 409,
  "code": "INSUFFICIENT_STOCK",
  "detail": "Tồn kho hiện tại không đủ cho số lượng trong giỏ.",
  "message": "Tồn kho hiện tại không đủ cho số lượng trong giỏ.",
  "variantId": 35,
  "availableQuantity": 2
}
```

| HTTP | `code` | Cách xử lý trên giao diện |
| --- | --- | --- |
| `400` | `VALIDATION_ERROR` | Chỉ rõ trường sai, giữ lại form để khách sửa. |
| `401` | `AUTH_REQUIRED` | Yêu cầu đăng nhập lại và quay về màn đang thao tác. |
| `403` | `FORBIDDEN` | Hiển thị thông báo tài khoản không có quyền quản trị. |
| `404` | `VARIANT_NOT_FOUND`, `CART_ITEM_NOT_FOUND` | Báo sản phẩm hoặc dòng đã thay đổi, tải lại dữ liệu. |
| `404` | `ORDER_NOT_FOUND` | Hiển thị trạng thái không tìm thấy và cho quay về danh sách đơn. |
| `409` | `CART_EMPTY`, `CART_CHANGED`, `CHECKOUT_CHANGED`, `PRICE_CHANGED`, `FLASH_SALE_CHANGED`, `INSUFFICIENT_STOCK`, `PRODUCT_UNAVAILABLE` | Giữ form giao hàng, làm mới giỏ hoặc báo giá rồi yêu cầu khách kiểm tra lại. |
| `409` | `COUPON_UNAVAILABLE` | Báo lỗi tại ô mã giảm giá và cho đổi hoặc bỏ mã. |
| `409` | `IDEMPOTENCY_CONFLICT` | Kiểm tra lại trạng thái yêu cầu hoặc lịch sử đơn trước khi gửi thao tác mới. |
| `409` | `ORDER_CANNOT_BE_CANCELLED`, `ORDER_RESOURCE_RELEASE_FAILED` | Tải lại chi tiết đơn, báo khách đơn không hủy được. |
| `409` | `ORDER_NOT_PAYABLE`, `PAYMENT_RETRY_UNAVAILABLE`, `PAYMENT_ATTEMPT_ACTIVE` | Tải lại chi tiết đơn và báo không tạo được link thanh toán mới. |
| `409` | `ORDER_STATUS_CONFLICT`, `INVALID_STATUS_TRANSITION` | Tải trạng thái mới nhất và chỉ hiện thao tác còn hợp lệ. |
| `422` | `ORDER_AMOUNT_INVALID` | Báo tổng tiền vượt giới hạn hỗ trợ. |
| `500` | `ORDER_CREATE_FAILED`, `PAYMENT_CREATE_FAILED` | Giữ form và khóa cũ để khách gửi lại. |
| `503` | `VNPAY_NOT_CONFIGURED` | Báo VNPay chưa dùng được, cho chọn COD. |

## Ca kiểm tra khi ghép frontend và backend

| Ca kiểm tra | Kết quả cần thấy |
| --- | --- |
| Thêm hai màu khác nhau của cùng sản phẩm | Giỏ có hai dòng theo hai `variantId`. Thêm lại cùng biến thể cộng vào đúng dòng. |
| Đổi số lượng vượt tồn, rồi xóa sản phẩm cuối | Giỏ giữ số lượng hợp lệ khi lỗi. Sau khi xóa, giỏ trống và tổng số lượng bằng 0. |
| Áp mã hợp lệ, thử mã hết hạn, rồi bỏ mã | Tổng tiền theo API, lỗi hiện ngay ở ô mã, bỏ mã đưa giảm giá về 0. |
| Giá hoặc tồn thay đổi sau khi xem trước | API từ chối tạo đơn theo báo giá cũ, khách vẫn giữ thông tin giao hàng để xem lại. |
| Gửi lại cùng yêu cầu COD sau khi mất kết nối | Khách nhận lại cùng mã đơn, lịch sử có một đơn. Giá dòng đơn giữ nguyên nếu sau đó đổi giá sản phẩm. |
| VNPay đang chờ, thành công, lỗi hoặc hết hạn | Trang kết quả đọc API, hiển thị đúng trạng thái và cho thử lại khi đơn còn trong 15 phút. Xác nhận lặp giữ một lần ghi nhận thanh toán. |
| Khách mở đơn hoặc giao dịch của tài khoản khác | Phản hồi 404. Khách gọi API admin nhận 403. |
| Hai admin cùng đổi một trạng thái | Một cập nhật hợp lệ. Người gửi theo trạng thái cũ nhận 409 và tải lại đơn. |
| Hoàn tất giao COD và mở dashboard | Đơn COD chuyển `delivered` và `paid`, số tiền và sản phẩm bán chạy khớp với cách tính ở mục 6. |

## Tham chiếu

- Bảng phân công đồ án, sheet **Phân công**, các dòng 5, 19–20, 26–27, 31–33 và 36–37.
- Công nghệ dự án và quy trình làm việc nhóm. [README](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/blob/develop/README.md) · [CONTRIBUTING](https://github.com/DaoDuy226/Website-ban-thiet-bi-dien-tu/blob/develop/CONTRIBUTING.md)
