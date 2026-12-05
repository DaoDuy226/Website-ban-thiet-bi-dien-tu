# Quy tắc làm việc với Git và Pull Request

## 1. Các nhánh

| Nhánh | Mục đích | Ai được merge |
|---|---|---|
| `main` | Code ổn định, dùng để demo/deploy | Nhóm trưởng, chỉ merge từ `develop` |
| `develop` | Nhánh tích hợp chung | Merge qua PR, cần 1 người duyệt |
| `feature/*` | Tính năng mới | Mỗi người tự tạo |
| `fix/*` | Sửa lỗi | Mỗi người tự tạo |

**Không push thẳng lên `main` hoặc `develop`.** Hai nhánh này được khóa trên GitHub.

## 2. Đặt tên nhánh

```
feature/be-<ten-viec>   # back-end, ví dụ feature/be-auth, feature/be-product-filter
feature/fe-<ten-viec>   # front-end, ví dụ feature/fe-cart, feature/fe-home
fix/<mo-ta-ngan>        # ví dụ fix/cart-total-wrong
docs/<mo-ta-ngan>       # tài liệu, ví dụ docs/api-list
```

Dùng chữ thường, không dấu, nối bằng gạch ngang.

## 3. Quy trình cho một việc

```bash
# 1. Cập nhật develop mới nhất
git checkout develop
git pull origin develop

# 2. Tạo nhánh riêng
git checkout -b feature/be-auth

# 3. Code, commit thường xuyên
git add .
git commit -m "feat(auth): thêm API đăng ký"

# 4. Trước khi mở PR, lấy code mới nhất từ develop và sửa xung đột (nếu có)
git pull origin develop

# 5. Đẩy nhánh lên GitHub
git push -u origin feature/be-auth
```

Sau đó lên GitHub, mở Pull Request **từ nhánh của mình vào `develop`** (không phải `main`).

## 4. Viết commit

Dạng: `<loại>(<phạm vi>): <mô tả ngắn>`

| Loại | Dùng khi |
|---|---|
| `feat` | Thêm tính năng |
| `fix` | Sửa lỗi |
| `refactor` | Sửa code nhưng không đổi chức năng |
| `style` | Giao diện, CSS, định dạng code |
| `docs` | Tài liệu |
| `chore` | Cấu hình, thư viện, việc lặt vặt |

Ví dụ: `feat(cart): thêm API cập nhật số lượng`, `fix(fe-login): sửa lỗi không lưu token`.

## 5. Quy tắc Pull Request

1. PR luôn vào `develop`. Chỉ nhóm trưởng mở PR `develop` → `main` khi đến mốc.
2. Mỗi PR làm **một việc**, càng nhỏ càng dễ duyệt (nên dưới ~400 dòng thay đổi).
3. Tiêu đề PR theo dạng commit, ví dụ `feat(auth): đăng ký, đăng nhập, JWT`.
4. Điền đầy đủ mẫu PR (mô tả, cách test, ảnh chụp nếu là giao diện).
5. Cần **ít nhất 1 người duyệt** (Approve) mới được merge. Không tự duyệt PR của mình.
6. Code phải chạy được trên máy mình và không còn xung đột với `develop`.
7. Không commit file bí mật: `appsettings.Development.json` có mật khẩu, `.env`, khóa VNPay, Cloudinary... Dùng file mẫu `*.example`.
8. Merge bằng **Squash and merge**, sau đó xóa nhánh trên GitHub.
9. Người duyệt nên phản hồi trong vòng 24 giờ.

## 6. Ai duyệt cho ai (gợi ý)

| Mảng | Người duyệt chính |
|---|---|
| Back-end | Nguyễn Đào Duy (hoặc một bạn back-end khác) |
| Front-end | Huỳnh Gia Phúc (hoặc một bạn front-end khác) |
| PR của nhóm trưởng | Một bạn back-end bất kỳ |

## 7. Khi bị xung đột (conflict)

```bash
git checkout feature/<nhanh-cua-ban>
git pull origin develop
# sửa các file bị conflict, giữ phần đúng
git add .
git commit -m "chore: giải quyết xung đột với develop"
git push
```

Không chắc thì hỏi nhóm trước khi xóa code của người khác.
