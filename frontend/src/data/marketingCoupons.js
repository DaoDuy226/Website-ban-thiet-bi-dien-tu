import { addCalendarDays, vietnamDate } from './adminOrders'

const minuteInVietnam = new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'Asia/Ho_Chi_Minh',
  dateStyle: 'short',
  timeStyle: 'short',
})

export const initialCouponFilters = { search: '', status: '', expiry: '' }
export const couponTypes = { fixedAmount: 'Số tiền cố định', percent: 'Phần trăm' }

export function couponDraft(coupon) {
  const today = vietnamDate()
  const localMinute = (value) => minuteInVietnam.format(new Date(value)).replace(' ', 'T')

  return {
    code: coupon?.code ?? '',
    description: coupon?.description ?? '',
    discountType: coupon?.discountType ?? 'fixedAmount',
    discountValue: coupon?.discountValue ?? '',
    maxDiscountAmount: coupon?.maxDiscountAmount ?? '',
    minOrderAmount: coupon?.minOrderAmount ?? '',
    startsAt: coupon ? localMinute(coupon.startsAt) : today + 'T00:00',
    endsAt: coupon ? localMinute(coupon.endsAt) : addCalendarDays(today, 7) + 'T23:59',
    usageLimit: coupon?.usageLimit ?? '',
    isActive: coupon?.isActive ?? true,
  }
}

export function validateCoupon(draft, usedCount = 0) {
  const errors = {}
  const code = draft.code.trim().toUpperCase()
  const discountValue = Number(draft.discountValue)
  const cap = draft.discountType === 'percent' ? draft.maxDiscountAmount : ''
  const minOrderAmount = Number(draft.minOrderAmount)
  const usageLimit = draft.usageLimit === '' ? null : Number(draft.usageLimit)
  const startsAt = parseVietnamMinute(draft.startsAt)
  const endsAt = parseVietnamMinute(draft.endsAt)
  const validInteger = (value, min, max = Number.MAX_SAFE_INTEGER) =>
    Number.isSafeInteger(value) && value >= min && value <= max

  if (!code || code.length > 50 || /\s/.test(code)) {
    errors.code = 'Nhập mã từ 1 đến 50 ký tự, không chứa khoảng trắng.'
  }
  if (draft.description.trim().length > 300) errors.description = 'Mô tả tối đa 300 ký tự.'
  if (draft.discountType === 'percent') {
    if (!validInteger(discountValue, 1, 100)) errors.discountValue = 'Nhập số nguyên từ 1 đến 100%.'
  } else if (!validInteger(discountValue, 1)) {
    errors.discountValue = 'Nhập số tiền giảm hợp lệ, lớn hơn 0 ₫.'
  }
  if (cap !== '' && !validInteger(Number(cap), 1)) errors.maxDiscountAmount = 'Nhập số tiền lớn hơn 0 ₫.'
  if (!validInteger(minOrderAmount, 0)) errors.minOrderAmount = 'Nhập số tiền từ 0 ₫ trở lên.'
  if (!startsAt) errors.startsAt = 'Chọn thời điểm bắt đầu hợp lệ.'
  if (!endsAt || (startsAt && endsAt <= startsAt)) {
    errors.endsAt = 'Thời điểm kết thúc phải sau thời điểm bắt đầu.'
  }
  if (usageLimit !== null && !validInteger(usageLimit, 1, 2147483647)) {
    errors.usageLimit = 'Nhập số nguyên dương tối đa 2.147.483.647.'
  } else if (usageLimit !== null && usageLimit < usedCount) {
    errors.usageLimit = 'Giới hạn không được thấp hơn số lượt đã dùng (' + usedCount + ').'
  }

  return {
    errors,
    values: {
      code,
      description: draft.description.trim() || null,
      discountType: draft.discountType,
      discountValue,
      maxDiscountAmount: cap === '' ? null : Number(cap),
      minOrderAmount,
      startsAt,
      endsAt,
      usageLimit,
      isActive: draft.isActive,
    },
  }
}

function parseVietnamMinute(value) {
  const localMinute = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)
  if (!localMinute || !isCalendarDate(value.slice(0, 10))) return null
  const date = new Date(value + ':00+07:00')
  return Number.isFinite(date.getTime()) ? date.toISOString() : null
}

export function isCalendarDate(value) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return false
  const date = new Date(value + 'T00:00:00Z')
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === value
}

export function couponPeriod(coupon, now = Date.now()) {
  if (Date.parse(coupon.endsAt) <= now) return { label: 'Hết hạn', tone: 'gray' }
  if (Date.parse(coupon.startsAt) > now) return { label: 'Chưa bắt đầu', tone: 'amber' }
  return { label: 'Trong hạn', tone: 'blue' }
}
