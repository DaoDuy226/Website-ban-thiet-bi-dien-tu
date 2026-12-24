export const CATALOG_CATEGORIES = [
  { slug: 'dien-thoai', name: 'Điện thoại', tagline: 'Flagship & 5G mới nhất' },
  { slug: 'laptop', name: 'Laptop', tagline: 'Ultrabook, Creator & Gaming' },
  { slug: 'may-tinh-bang', name: 'Máy tính bảng', tagline: 'Mỏng nhẹ, màn hình lớn' },
  { slug: 'dong-ho-thong-minh', name: 'Đồng hồ thông minh', tagline: 'Theo dõi sức khỏe & thể thao' },
  { slug: 'phu-kien', name: 'Phụ kiện', tagline: 'Âm thanh, sạc nhanh, bàn phím' },
]

export const CATALOG_BRANDS = [
  { slug: 'apple', name: 'Apple' },
  { slug: 'samsung', name: 'Samsung' },
  { slug: 'xiaomi', name: 'Xiaomi' },
  { slug: 'asus', name: 'ASUS' },
  { slug: 'dell', name: 'Dell' },
]

export const PRICE_BOUNDS = {
  min: 0,
  max: 50000000,
  step: 500000,
}

export const PRICE_PRESETS = [
  { id: 'under-10m', label: 'Dưới 10 triệu', min: 0, max: 10000000 },
  { id: '10m-20m', label: '10 – 20 triệu', min: 10000000, max: 20000000 },
  { id: '20m-30m', label: '20 – 30 triệu', min: 20000000, max: 30000000 },
  { id: 'over-30m', label: 'Trên 30 triệu', min: 30000000, max: 50000000 },
]

export const SPEC_FILTER_GROUPS = [
  {
    key: 'ram',
    label: 'Dung lượng RAM',
    options: ['8 GB', '12 GB', '16 GB', '32 GB'],
  },
  {
    key: 'storage',
    label: 'Bộ nhớ / Ổ cứng',
    options: ['128 GB', '256 GB', '512 GB', '1 TB'],
  },
  {
    key: 'refreshRate',
    label: 'Tần số quét màn hình',
    options: ['60 Hz', '120 Hz', '144 Hz', '240 Hz'],
  },
  {
    key: 'connectivity',
    label: 'Kết nối hỗ trợ',
    options: ['5G', 'Wi-Fi 7', 'USB-C'],
  },
]

export const SORT_OPTIONS = [
  { value: 'featured', label: 'Phổ biến' },
  { value: 'price-asc', label: 'Giá thấp → cao' },
  { value: 'price-desc', label: 'Giá cao → thấp' },
  { value: 'newest', label: 'Mới nhất' },
  { value: 'rating-desc', label: 'Đánh giá cao' },
  { value: 'discount-desc', label: 'Giảm giá nhiều' },
]

export const PAGE_SIZE_OPTIONS = [6, 9, 12]
