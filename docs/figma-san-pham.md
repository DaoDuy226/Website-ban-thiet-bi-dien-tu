# Figma phân hệ sản phẩm

Thiết kế của **Đặng Đăng Khoa** (Front-end sản phẩm) cho đồ án **Website bán thiết bị điện tử**.

[Mở bản thiết kế trên Figma](https://www.figma.com/design/5FnSpx8zHPQ32WG69z7ciO)

## Các trang trong file Figma

| Trang Figma | Nội dung |
| --- | --- |
| **Sản phẩm desktop** (1440px) | 4 màn hình chuẩn lưới Bootstrap 5 (container 1320px): **Danh mục sản phẩm** (bộ lọc danh mục/hãng/giá/thông số, sắp xếp, phân trang, thanh so sánh nổi), **Chi tiết sản phẩm** (gallery ảnh, chọn biến thể màu/dung lượng theo `variantId`, bảng thông số + Popper tooltip, VideoJS review, đánh giá), **So sánh sản phẩm** (so sánh đến 4 máy, bật/tắt chỉ hiện điểm khác biệt, highlight thông số tốt nhất), **Yêu thích & Tìm kiếm Debounce** (dropdown tìm kiếm tức thì Lodash 300ms, thông báo giảm giá, trạng thái trống Empty State) |
| **Sản phẩm mobile & trạng thái** (390px) | Bản responsive mobile cho cả 4 màn hình: Danh mục 2 cột + thanh lọc gọn, Chi tiết với sticky CTA bar, So sánh 2 cột + công tắc khác biệt, Yêu thích & gợi ý tìm kiếm debounce |
| **Design System & Bàn giao** | 19 Figma Color Variables, 10 Spacing/Radii Variables, 11 Text Styles (`Be Vietnam Pro` & `JetBrains Mono`), 3 Effect Styles (đổ bóng Card / Hover / Popover), thư viện Component & Variants (`Button`, `Badge`, `SpecTooltip`) và đặc tả hiệu ứng Front-end |

## Quy ước giao diện & Khả năng mở rộng

- **Nhận diện & Bố cục:** Dùng nhận diện tạm thời **Mạch** (đồng bộ với nhánh `docs/figma-mua-hang-admin`) với tông màu sáng hiện đại (`#F8FAFC` nền canvas, `#FFFFFF` bề mặt thẻ, `#2563EB` màu nhấn chính, `#0F172A` tương phản cao), dễ ghép vào layout chung của Huỳnh Gia Phúc.
- **Bám sát dữ liệu Back-end:** Tương thích với `Product`, `ProductVariant` (`Color`, `Storage`, `Price`, `OriginalPrice`, `StockQuantity`, `variantId` gửi lên `POST /api/cart/items`), `ProductImage` và `Specifications` (JSON) trong [docs/database.md](database.md).
- **Đặc tả hiệu ứng & thư viện dự kiến:**
  - **Hover & Micro-interactions:** Nâng thẻ `translateY(-4px)` + `Shadow/Card Hover` (`220ms`), zoom nhẹ ảnh `scale(1.04)` (`300ms`).
  - **Tìm kiếm thông minh (Lodash):** `_.debounce(..., 300)` kèm gợi ý tức thì và lịch sử tìm kiếm.
  - **Tooltip thông số (Popper.js):** Hiển thị giải thích thuật ngữ kỹ thuật khi hover/focus biểu tượng `(i)` ở trang Chi tiết và So sánh.
  - **Video Review (VideoJS):** Trình phát tùy biến đồng bộ màu thương hiệu, hỗ trợ chọn chất lượng và tốc độ phát.
  - **Bay vào giỏ (AnimeJS):** Nút *Thêm vào giỏ hàng* thiết kế sẵn điểm neo để ghép hiệu ứng bay vào giỏ của nhóm.

> **Lưu ý:** Trước khi nhờ thành viên trong nhóm duyệt PR, mở file Figma ở link trên và kiểm tra quyền chia sẻ **Share → Anyone with the link (Can view)**.
