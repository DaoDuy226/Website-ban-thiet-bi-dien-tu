const vietnamTimeZone = 'Asia/Ho_Chi_Minh'
const money = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' })
const dateTime = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short', timeZone: vietnamTimeZone })
const calendar = new Intl.DateTimeFormat('sv-SE', { dateStyle: 'short', timeZone: vietnamTimeZone })

export const formatAdminMoney = (value) => money.format(value)
export const formatAdminDateTime = (value) => dateTime.format(new Date(value))
export const vietnamDate = (value = new Date()) => calendar.format(new Date(value))

export const orderStatuses = {
  pending_payment: { label: 'Chờ thanh toán', tone: 'amber' },
  pending_confirmation: { label: 'Chờ xác nhận', tone: 'amber' },
  confirmed: { label: 'Đã xác nhận', tone: 'blue' },
  shipping: { label: 'Đang giao', tone: 'blue' },
  delivered: { label: 'Đã giao', tone: 'green' },
  cancelled: { label: 'Đã hủy', tone: 'gray' },
}

export const paymentStatuses = {
  unpaid: { label: 'Chưa thanh toán', tone: 'amber' },
  paid: { label: 'Đã thanh toán', tone: 'green' },
}

export const paymentMethods = { cod: 'COD', vnpay: 'VNPay' }

export function addCalendarDays(day, offset) {
  const date = new Date(`${day}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + offset)
  return date.toISOString().slice(0, 10)
}

const advanceOrder = {
  pending_confirmation: { status: 'confirmed', label: 'Xác nhận đơn' },
  confirmed: { status: 'shipping', label: 'Bắt đầu giao hàng' },
  shipping: { status: 'delivered', label: 'Xác nhận đã giao' },
}
const cancelOrder = { status: 'cancelled', label: 'Hủy đơn' }

export function availableOrderActions(order) {
  const advance = advanceOrder[order.orderStatus]
  if (!advance) return []
  if (order.orderStatus === 'shipping') {
    return order.paymentMethod === 'cod' && order.paymentStatus === 'unpaid'
      ? [{ ...advance, label: 'Xác nhận đã giao và thu COD' }]
      : [advance]
  }
  return order.paymentStatus === 'unpaid' ? [advance, cancelOrder] : [advance]
}
