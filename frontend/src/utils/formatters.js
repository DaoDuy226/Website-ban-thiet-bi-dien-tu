/**
 * Định dạng số nguyên VND theo chuẩn Việt Nam (ví dụ: 31.990.000₫).
 */
export function formatVnd(amount) {
  const numeric = Number(amount)
  if (!Number.isFinite(numeric)) return '0₫'
  return `${Math.round(numeric).toLocaleString('vi-VN')}₫`
}

/**
 * Định dạng rút gọn cho nhãn khoảng giá (ví dụ: 10tr, 25,5tr, 500k).
 */
export function formatCompactVnd(amount) {
  const numeric = Number(amount)
  if (!Number.isFinite(numeric) || numeric <= 0) return '0₫'
  if (numeric >= 1000000) {
    const millions = numeric / 1000000
    const formatted = Number.isInteger(millions)
      ? String(millions)
      : millions.toFixed(1).replace('.', ',')
    return `${formatted}tr`
  }
  if (numeric >= 1000) {
    return `${Math.round(numeric / 1000)}k`
  }
  return `${numeric}₫`
}

/**
 * Tính phần trăm giảm giá làm tròn, trả về null nếu không giảm.
 */
export function calcDiscountPercent(price, originalPrice) {
  const sale = Number(price)
  const original = Number(originalPrice)
  if (!Number.isFinite(sale) || !Number.isFinite(original) || original <= sale || original <= 0) {
    return null
  }
  const percent = Math.round(((original - sale) / original) * 100)
  return percent > 0 ? percent : null
}

/**
 * Chuẩn hóa chuỗi tiếng Việt để tìm kiếm không phân biệt hoa/thường và dấu khoảng trắng thừa.
 */
export function normalizeVietnamese(value) {
  return String(value ?? '')
    .trim()
    .replace(/\s+/g, ' ')
    .toLocaleLowerCase('vi')
}
