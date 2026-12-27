import { calcDiscountPercent, formatVnd } from './formatters'

function toPositiveNumber(value) {
  const numeric = Number(value)
  return Number.isFinite(numeric) && numeric > 0 ? numeric : null
}

/**
 * Tính giá hiển thị cho một biến thể theo DTO thật của BE:
 * ưu tiên variant.flashSale ({ flashSaleId, salePrice, discountPercent, remaining, endsAt }),
 * có hỗ trợ fallback variant.flashSalePrice nếu nơi gọi tự truyền.
 */
export function getVariantPricing(variant) {
  const basePrice = Number(variant?.price)
  const safeBasePrice = Number.isFinite(basePrice) && basePrice > 0 ? basePrice : 0
  const rawOriginal = toPositiveNumber(variant?.originalPrice)
  const nestedFlash = variant?.flashSale && typeof variant.flashSale === 'object' ? variant.flashSale : null
  const rawFlashPrice = toPositiveNumber(nestedFlash?.salePrice ?? variant?.flashSalePrice)
  const isFlashSale = Boolean(rawFlashPrice && safeBasePrice > 0 && rawFlashPrice < safeBasePrice)

  if (isFlashSale) {
    const comparePrice = safeBasePrice
    const apiDiscount = Number(nestedFlash?.discountPercent)
    const discountPercent =
      Number.isFinite(apiDiscount) && apiDiscount > 0
        ? Math.round(apiDiscount)
        : calcDiscountPercent(rawFlashPrice, comparePrice)
    const remaining =
      nestedFlash?.remaining !== undefined && nestedFlash?.remaining !== null
        ? Math.max(0, Math.round(Number(nestedFlash.remaining) || 0))
        : null

    return {
      isFlashSale: true,
      flashSaleId: nestedFlash?.flashSaleId ?? null,
      flashSalePrice: rawFlashPrice,
      flashSaleRemaining: remaining,
      flashSaleEndsAt: nestedFlash?.endsAt ?? null,
      effectivePrice: rawFlashPrice,
      comparePrice,
      discountPercent,
    }
  }

  const comparePrice = rawOriginal && rawOriginal > safeBasePrice ? rawOriginal : null
  return {
    isFlashSale: false,
    flashSaleId: null,
    flashSalePrice: null,
    flashSaleRemaining: null,
    flashSaleEndsAt: null,
    effectivePrice: safeBasePrice,
    comparePrice,
    discountPercent: comparePrice ? calcDiscountPercent(safeBasePrice, comparePrice) : null,
  }
}

/**
 * Kiểm tra thời gian còn lại tới mốc targetIso và định dạng bộ đếm ngược.
 */
export function formatCountdown(targetIso, nowMs = Date.now()) {
  const targetMs = new Date(targetIso).getTime()
  if (!Number.isFinite(targetMs)) {
    return { totalMs: 0, expired: true, days: 0, hours: 0, minutes: 0, seconds: 0, label: '00:00:00' }
  }
  const totalMs = Math.max(0, targetMs - nowMs)
  const totalSeconds = Math.floor(totalMs / 1000)
  const days = Math.floor(totalSeconds / 86400)
  const hours = Math.floor((totalSeconds % 86400) / 3600)
  const minutes = Math.floor((totalSeconds % 3600) / 60)
  const seconds = totalSeconds % 60
  const pad = (n) => String(n).padStart(2, '0')
  const label = days > 0 ? `${days}d ${pad(hours)}:${pad(minutes)}:${pad(seconds)}` : `${pad(hours)}:${pad(minutes)}:${pad(seconds)}`
  return { totalMs, expired: totalMs <= 0, days, hours, minutes, seconds, label }
}

/**
 * Chuyển chuỗi ISO (hoặc Date) sang giá trị YYYY-MM-DDTHH:mm theo giờ local cho input datetime-local.
 */
export function toDateTimeLocalInput(value) {
  if (!value) return ''
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (n) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

/**
 * Chuyển giá trị từ input datetime-local (giờ local) sang chuỗi ISO UTC.
 */
export function fromDateTimeLocalInput(value) {
  if (!value) return ''
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  return date.toISOString()
}

/**
 * Định dạng mốc thời gian hiển thị tiếng Việt gọn gàng.
 */
export function formatFlashSaleTime(value) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return '—'
  return date.toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

const STATUS_META = {
  running: { key: 'running', label: 'Đang diễn ra', tone: 'green' },
  upcoming: { key: 'upcoming', label: 'Sắp diễn ra', tone: 'blue' },
  ended: { key: 'ended', label: 'Đã kết thúc', tone: 'gray' },
  inactive: { key: 'inactive', label: 'Đang tắt', tone: 'amber' },
}

/**
 * Xác định trạng thái vòng đời của một đợt Flash Sale theo chuẩn BE (running | upcoming | ended | inactive).
 */
export function getCampaignStatus(campaign, nowMs = Date.now()) {
  const startMs = new Date(campaign?.startsAt).getTime()
  const endMs = new Date(campaign?.endsAt).getTime()
  if (Number.isFinite(startMs) && Number.isFinite(endMs)) {
    if (endMs <= nowMs) return STATUS_META.ended
    if (!campaign?.isActive) return STATUS_META.inactive
    if (startMs > nowMs) return STATUS_META.upcoming
    return STATUS_META.running
  }
  return STATUS_META[campaign?.status] ?? STATUS_META.inactive
}

/**
 * Kiểm tra hợp lệ thông tin đợt Flash Sale trên UI khớp ràng buộc BE (tên <= 200, EndsAt > StartsAt, EndsAt > now).
 */
export function validateFlashSaleCampaign(form, { requireFutureEnd = true } = {}) {
  const name = String(form?.name ?? '').trim()
  if (!name) return 'Vui lòng nhập tên đợt Flash Sale.'
  if (name.length > 200) return 'Tên đợt Flash Sale tối đa 200 ký tự.'
  const startMs = new Date(form?.startsAt).getTime()
  const endMs = new Date(form?.endsAt).getTime()
  if (!Number.isFinite(startMs)) return 'Vui lòng chọn thời gian bắt đầu hợp lệ.'
  if (!Number.isFinite(endMs)) return 'Vui lòng chọn thời gian kết thúc hợp lệ.'
  if (endMs <= startMs) return 'Thời gian kết thúc phải sau thời gian bắt đầu.'
  if (requireFutureEnd && endMs <= Date.now()) return 'Thời gian kết thúc phải ở tương lai.'
  return ''
}

/**
 * Kiểm tra hợp lệ biến thể Flash Sale trên UI khớp ràng buộc BE (1..100000 suất, SalePrice < giá gốc).
 */
export function validateFlashSaleItem(form, basePrice, existingItems = [], editingItemId = null) {
  const variantId = Number(form?.variantId)
  if (!Number.isInteger(variantId) || variantId <= 0) {
    return 'Vui lòng chọn biến thể sản phẩm.'
  }

  const salePrice = Number(form?.salePrice)
  if (!Number.isFinite(salePrice) || salePrice <= 0) {
    return 'Giá Flash Sale phải là số dương.'
  }
  if (!Number.isInteger(salePrice)) {
    return 'Giá Flash Sale phải là số nguyên (VND).'
  }

  const original = Number(basePrice)
  if (Number.isFinite(original) && original > 0 && salePrice >= original) {
    return `Giá Flash Sale (${formatVnd(salePrice)}) phải nhỏ hơn giá gốc (${formatVnd(original)}).`
  }

  const quantity = Number(form?.quantity)
  if (!Number.isInteger(quantity) || quantity < 1 || quantity > 100000) {
    return 'Số suất Flash Sale phải là số nguyên từ 1 đến 100.000.'
  }

  if (editingItemId === null) {
    const duplicate = (existingItems || []).find((item) => item.variantId === variantId)
    if (duplicate) {
      return 'Biến thể này đã có trong đợt Flash Sale. Hãy dùng nút Sửa ở bảng bên dưới.'
    }
  }

  return ''
}

/**
 * Trích xuất thông báo lỗi dễ đọc từ phản hồi ProblemDetails của ASP.NET Core.
 */
export function extractApiError(error, fallback = 'Đã xảy ra lỗi. Vui lòng thử lại.') {
  const status = error?.response?.status
  const data = error?.response?.data

  if (data?.errors && typeof data.errors === 'object') {
    const messages = Object.values(data.errors)
      .flatMap((entry) => (Array.isArray(entry) ? entry : [entry]))
      .map((item) => String(item).trim())
      .filter(Boolean)
    if (messages.length > 0) return messages.join(' ')
  }

  if (typeof data?.detail === 'string' && data.detail.trim()) return data.detail.trim()
  if (typeof data?.message === 'string' && data.message.trim()) return data.message.trim()
  if (typeof data?.title === 'string' && data.title.trim()) return data.title.trim()
  if (typeof data === 'string' && data.trim() && data.length < 240) return data.trim()

  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
  if (status === 403) return 'Bạn không có quyền truy cập chức năng quản lý Flash Sale.'
  if (status === 404) return 'Không tìm thấy đợt hoặc biến thể Flash Sale trên máy chủ.'
  if (status === 409) return 'Dữ liệu Flash Sale bị xung đột (trùng khung giờ hoặc đã có đơn hàng).'
  if (!error?.response) return 'Không thể kết nối máy chủ API. Vui lòng kiểm tra backend và thử lại.'
  return fallback
}
