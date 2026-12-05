# Hướng dẫn tạo repo GitHub (dành cho nhóm trưởng)

Làm một lần, khoảng 10 phút.

## Bước 1. Tạo repo trống trên GitHub

1. Vào https://github.com/new
2. Tên repo: `website-ban-thiet-bi-dien-tu`
3. Chọn **Private** (hoặc Public nếu giảng viên yêu cầu)
4. **Không** tick "Add a README", ".gitignore", "license" (bộ khung đã có sẵn)
5. Bấm **Create repository**, copy link repo (dạng `https://github.com/<ten-ban>/website-ban-thiet-bi-dien-tu.git`)

## Bước 2. Đẩy bộ khung lên, tạo nhánh main và develop

Giải nén file zip, mở terminal trong thư mục `website-ban-thiet-bi-dien-tu`:

```bash
git remote add origin https://github.com/<ten-ban>/website-ban-thiet-bi-dien-tu.git
git push -u origin main
git push -u origin develop
```

(Bộ khung đã có sẵn lịch sử git với hai nhánh `main` và `develop`.)

## Bước 3. Đặt `develop` làm nhánh mặc định

Settings → General → Default branch → đổi sang `develop` → Update.
Nhờ vậy PR mới sẽ tự nhắm vào `develop`.

## Bước 4. Khóa nhánh main và develop

Settings → Branches → **Add classic branch protection rule** (hoặc Rules → Rulesets):

Làm cho `main`, rồi lặp lại cho `develop`:

- Branch name pattern: `main` (lần 2: `develop`)
- [x] Require a pull request before merging
  - [x] Require approvals: **1**
  - [x] Dismiss stale pull request approvals when new commits are pushed
- [x] Require conversation resolution before merging
- [ ] Allow force pushes: **để tắt**
- [ ] Allow deletions: **để tắt**

Lưu ý: với repo **Private** trên tài khoản GitHub Free, branch protection có thể không được áp dụng. Cách xử lý: để repo Public, hoặc đăng ký GitHub Student Developer Pack (https://education.github.com/pack) để có GitHub Pro miễn phí.

## Bước 5. Cài đặt merge

Settings → General → Pull Requests:

- [x] Allow squash merging (để mặc định)
- [ ] Allow merge commits, [ ] Allow rebase merging: có thể tắt cho gọn lịch sử
- [x] Automatically delete head branches

## Bước 6. Mời thành viên

Settings → Collaborators → **Add people**, mời 5 bạn bằng username GitHub hoặc email:
Trương Sĩ Duy, Nguyễn Trường Nguyên, Huỳnh Gia Phúc, Đặng Đăng Khoa, Lê Huỳnh Thanh Phương.

## Bước 7. Gửi cho nhóm

Gửi link repo và nhắc mọi người đọc `CONTRIBUTING.md` trước khi bắt đầu code.
