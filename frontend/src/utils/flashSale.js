import { calcDiscountPercent, formatVnd } from './formatters'

function toPositiveNumber(value) {
  const numeric = Number(value)
  return Number.isFinite(numeric) && numeric > 0 ? numeric : null
}

/**
 * Tính giá hiển thị cho một biến thể có xét đến flashSalePrice (nếu hợp lệ và nhỏ hơn giá gốc).
 */
export function getVariantPricing(variant) {
  const basePrice = Number(variant?.price)
  const safeBasePrice = Number.isFinite(basePrice) && basePrice > 0 ? basePrice : 0
  const rawOriginal = toPositiveNumber(variant?.originalPrice)
  const rawFlashPrice = toPositiveNumber(variant?.flashSalePrice)
  const isFlashSale = Boolean(rawFlashPrice && safeBasePrice > 0 && rawFlashPrice < safeBasePrice)

  if (isFlashSale) {
    const comparePrice = rawOriginal && rawOriginal > safeBasePrice ? rawOriginal : safeBasePrice
    return {
      isFlashSale: true,
      flashSalePrice: rawFlashPrice,
      effectivePrice: rawFlashPrice,
      comparePrice,
      discountPercent: calcDiscountPercent(rawFlashPrice, comparePrice),
    }
  }

  const comparePrice = rawOriginal && rawOriginal > safeBasePrice ? rawOriginal : null
  return {
    isFlashSale: false,
    flashSalePrice: null,
    effectivePrice: safeBasePrice,
    comparePrice,
    discountPercent: comparePrice ? calcDiscountPercent(safeBasePrice, comparePrice) : null,
  }
}

/**
 * Kiểm tra thời gian còn lại tới mốc endsAt và định dạng bộ đếm ngược.
 */
export function formatCountdown(endsAt, nowMs = Date.now()) {
  const endMs = new Date(endsAt).getTime()
  if (!Number.isFinite(endMs)) {
    return { totalMs: 0, expired: true, days: 0, hours: 0, minutes: 0, seconds: 0, label: '00:00:00' }
  }
  const totalMs = Math.max(0, endMs - nowMs)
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

/**
 * Xác định trạng thái vòng đời của một đợt Flash Sale.
 */
export function getCampaignStatus(campaign, nowMs = Date.now()) {
  if (!campaign?.isActive) {
    return { key: 'disabled', label: 'Đang tắt', tone: 'gray' }
  }
  const startMs = new Date(campaign.startsAt).getTime()
  const endMs = new Date(campaign.endsAt).getTime()
  if (!Number.isFinite(startMs) || !Number.isFinite(endMs) || endMs <= nowMs) {
    return { key: 'ended', label: 'Đã kết thúc', tone: 'gray' }
  }
  if (startMs > nowMs) {
    return { key: 'upcoming', label: 'Sắp diễn ra', tone: 'blue' }
  }
  return { key: 'active', label: 'Đang diễn ra', tone: 'green' }
}

export function timeRangesOverlap(startA, endA, startB, endB) {
  const sA = new Date(startA).getTime()
  const eA = new Date(endA).getTime()
  const sB = new Date(startB).getTime()
  const eB = new Date(endB).getTime()
  if (![sA, eA, sB, eB].every(Number.isFinite)) return false
  return sA < eB && sB < eA
}

/**
 * Kiểm tra hợp lệ thông tin đợt Flash Sale trên UI trước khi gọi API.
 */
export function validateFlashSaleCampaign(form) {
  const name = String(form?.name ?? '').trim()
  if (!name) return 'Vui lòng nhập tên đợt Flash Sale.'
  if (name.length > 150) return 'Tên đợt Flash Sale tối đa 150 ký tự.'
  const startMs = new Date(form?.startsAt).getTime()
  const endMs = new Date(form?.endsAt).getTime()
  if (!Number.isFinite(startMs)) return 'Vui lòng chọn thời gian bắt đầu hợp lệ.'
  if (!Number.isFinite(endMs)) return 'Vui lòng chọn thời gian kết thúc hợp lệ.'
  if (endMs <= startMs) return 'Thời gian kết thúc phải sau thời gian bắt đầu.'
  return ''
}

/**
 * Kiểm tra hợp lệ biến thể Flash Sale trên UI (giá sale, số lượng, trùng biến thể, chồng lịch).
 */
export function validateFlashSaleItem(form, basePrice, campaigns = [], currentCampaignId = null, currentItemId = null) {
  const variantId = Number(form?.productVariantId)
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
  if (!Number.isInteger(quantity) || quantity < 1) {
    return 'Số lượng Flash Sale phải là số nguyên từ 1 trở lên.'
  }

  const currentCampaign = campaigns.find((item) => item.id === currentCampaignId)
  if (currentCampaign) {
    const duplicate = (currentCampaign.items || []).find(
      (item) => item.productVariantId === variantId && item.id !== currentItemId,
    )
    if (duplicate) {
      return 'Biến thể này đã có trong đợt Flash Sale hiện tại.'
    }

    if (currentCampaign.isActive) {
      const overlapping = campaigns.find(
        (other) =>
          other.id !== currentCampaignId &&
          other.isActive &&
          timeRangesOverlap(currentCampaign.startsAt, currentCampaign.endsAt, other.startsAt, other.endsAt) &&
          (other.items || []).some((item) => item.productVariantId === variantId),
      )
      if (overlapping) {
        return `Biến thể này bị chồng thời gian với đợt “${overlapping.name}”.`
      }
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
  if (status === 403) return 'Bạn không có quyền thực hiện thao tác quản lý Flash Sale.'
  if (status === 409) return 'Dữ liệu Flash Sale bị xung đột (có thể do chồng thời gian cho cùng biến thể).'
  return fallback
}
