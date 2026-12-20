import { addCalendarDays, vietnamDate } from '../data/adminOrders'

export const marketingCouponPreviewEnabled = import.meta.env.DEV &&
  import.meta.env.VITE_MARKETING_COUPONS_PREVIEW === 'true'

const today = vietnamDate()
const day = (offset) => addCalendarDays(today, offset)
const vietnamStart = (offset) => new Date(day(offset) + 'T00:00:00+07:00').toISOString()
const rule = {
  discountType: 'fixedAmount',
  minOrderAmount: 1000000,
  maxDiscountAmount: null,
  usageLimit: null,
  isActive: true,
}
let coupons = [
  { ...rule, id: 1, code: 'MACH100', description: 'Ưu đãi cho đơn thiết bị điện tử', discountValue: 100000, startsAt: vietnamStart(-30), endsAt: vietnamStart(21), usedCount: 18, usageLimit: 120 },
  { ...rule, id: 2, code: 'TECH10', description: 'Ưu đãi khi mua phụ kiện', discountType: 'percent', discountValue: 10, maxDiscountAmount: 200000, startsAt: vietnamStart(-14), endsAt: vietnamStart(14), usedCount: 12, usageLimit: 80 },
  { ...rule, id: 3, code: 'AUDIO50', discountValue: 50000, startsAt: vietnamStart(-12), endsAt: vietnamStart(12), usedCount: 6, isActive: false },
  { ...rule, id: 4, code: 'WEEKEND', discountValue: 80000, startsAt: vietnamStart(-40), endsAt: vietnamStart(-16), usedCount: 24 },
  { ...rule, id: 5, code: 'GEAR200', discountValue: 200000, startsAt: vietnamStart(4), endsAt: vietnamStart(18), usedCount: 0, usageLimit: 45 },
]
let nextId = 6

const couponActivity = [
  { date: day(-9), code: 'TECH10', orderCount: 4, totalDiscount: 540000, revenue: 7250000 },
  { date: day(-5), code: 'MACH100', orderCount: 5, totalDiscount: 500000, revenue: 9150000 },
  { date: day(-3), code: 'TECH10', orderCount: 8, totalDiscount: 1280000, revenue: 15000000 },
  { date: day(-1), code: 'MACH100', orderCount: 9, totalDiscount: 900000, revenue: 17600000 },
  { date: today, code: 'MACH100', orderCount: 4, totalDiscount: 400000, revenue: 6100000 },
]
const flashActivity = [
  { date: day(-8), name: 'Giờ vàng phụ kiện', quantitySold: 6, revenue: 4150000 },
  { date: day(-4), name: 'Giờ vàng phụ kiện', quantitySold: 12, revenue: 8590000 },
  { date: day(-1), name: 'Nâng cấp thiết bị', quantitySold: 4, revenue: 8700000 },
  { date: today, name: 'Nâng cấp thiết bị', quantitySold: 3, revenue: 6100000 },
]

export function readPreviewCoupons() {
  return coupons
}

export function savePreviewCoupon(id, values) {
  if (coupons.some((coupon) => coupon.id !== id && coupon.code === values.code)) {
    return { errors: { code: 'Mã giảm giá này đã tồn tại.' } }
  }
  const previous = coupons.find((coupon) => coupon.id === id)
  const updated = { id: previous?.id ?? nextId++, usedCount: previous?.usedCount ?? 0, ...values }
  coupons = previous
    ? coupons.map((coupon) => coupon.id === id ? updated : coupon)
    : [updated, ...coupons]
  return { coupon: updated }
}

export function setPreviewCouponActive(id, isActive) {
  coupons = coupons.map((coupon) => coupon.id === id ? { ...coupon, isActive } : coupon)
}

function summarizeActivity(activity, range, key, metrics) {
  const results = new Map()
  for (const row of activity) {
    if (row.date < range.from || row.date > range.to) continue
    const totals = results.get(row[key]) ?? { [key]: row[key] }
    for (const metric of metrics) totals[metric] = (totals[metric] ?? 0) + row[metric]
    results.set(row[key], totals)
  }
  return Array.from(results.values()).sort((a, b) => b.revenue - a.revenue)
}

export function readPreviewPromotionStats(range) {
  return {
    coupons: summarizeActivity(couponActivity, range, 'code', ['orderCount', 'totalDiscount', 'revenue']),
    flashSales: summarizeActivity(flashActivity, range, 'name', ['quantitySold', 'revenue']),
  }
}
