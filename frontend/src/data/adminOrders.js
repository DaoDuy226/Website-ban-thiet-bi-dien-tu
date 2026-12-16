import { sampleProducts } from './products'

export const adminOrdersStorageKey = 'mach_admin_demo_orders_v1'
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

const fixtureOrders = [
  { daysAgo: 0, name: 'Nguyễn Minh An', status: 'pending_confirmation', method: 'cod', lines: [['phone-pro', 1], ['headphones', 1]], discount: 100000 },
  { daysAgo: 0, name: 'Trần Hoài Vy', status: 'pending_payment', method: 'vnpay', lines: [['galaxy-s', 1]] },
  { daysAgo: 1, name: 'Lê Nhật Nam', status: 'shipping', method: 'cod', lines: [['macbook-air', 1]] },
  { daysAgo: 1, name: 'Phạm Ngọc Linh', status: 'confirmed', method: 'vnpay', lines: [['phone-pro', 1]], paidDaysAgo: 1 },
  { daysAgo: 2, name: 'Võ Minh Khôi', status: 'delivered', method: 'cod', lines: [['headphones', 2]], paidDaysAgo: 0 },
  { daysAgo: 2, name: 'Đỗ Thảo My', status: 'cancelled', method: 'cod', lines: [['macbook-air', 1]] },
  { daysAgo: 3, name: 'Bùi Anh Tú', status: 'delivered', method: 'vnpay', lines: [['macbook-air', 1], ['headphones', 1]], paidDaysAgo: 3, discount: 100000 },
  { daysAgo: 4, name: 'Hồ Mai Anh', status: 'confirmed', method: 'cod', lines: [['galaxy-s', 1]] },
  { daysAgo: 5, name: 'Dương Đức Long', status: 'delivered', method: 'cod', lines: [['phone-pro', 1]], paidDaysAgo: 3 },
  { daysAgo: 6, name: 'Phan Gia Hân', status: 'shipping', method: 'vnpay', lines: [['headphones', 1]], paidDaysAgo: 6 },
  { daysAgo: 8, name: 'Đặng Quốc Bảo', status: 'delivered', method: 'cod', lines: [['galaxy-s', 1]], paidDaysAgo: 5, shippingFee: 30000 },
  { daysAgo: 10, name: 'Mai Thanh Hà', status: 'delivered', method: 'vnpay', lines: [['headphones', 2]], paidDaysAgo: 10 },
]

const variants = {
  'phone-pro': 'Titan đen · 128 GB',
  'galaxy-s': 'Titan xám · 256 GB',
  'macbook-air': 'Xanh đen · 16 GB RAM · SSD 256 GB',
  headphones: 'Đen',
}

export function addCalendarDays(day, offset) {
  const date = new Date(`${day}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + offset)
  return date.toISOString().slice(0, 10)
}

function buildDemoOrders() {
  const now = Date.now()
  const today = vietnamDate(now)
  const timestamp = (daysAgo, time) => {
    const planned = Date.parse(`${addCalendarDays(today, -daysAgo)}T${time}+07:00`)
    return new Date(Math.min(planned, now)).toISOString()
  }

  return fixtureOrders.map((fixture, index) => {
    const orderId = String(512 - index)
    const createdAt = timestamp(fixture.daysAgo, index % 2 === 0 ? '09:15:00' : '08:20:00')
    const paidAt = fixture.paidDaysAgo === undefined ? null : timestamp(fixture.paidDaysAgo, '11:30:00')
    const items = fixture.lines.map(([id, quantity]) => {
      const product = sampleProducts.find((entry) => entry.id === id)
      return {
        productId: product.id,
        productName: product.name,
        variantName: variants[id],
        image: product.image,
        unitPrice: product.price,
        quantity,
        lineTotal: product.price * quantity,
      }
    })
    const subtotal = items.reduce((sum, item) => sum + item.lineTotal, 0)
    const discountAmount = fixture.discount ?? 0
    const shippingFee = fixture.shippingFee ?? 0
    const initialStatus = fixture.method === 'cod' ? 'pending_confirmation' : 'pending_payment'
    const history = [{ status: initialStatus, at: createdAt }]
    if (fixture.status !== initialStatus) history.push({ status: fixture.status, at: paidAt ?? createdAt })
    return {
      orderId,
      orderNumber: `DH${orderId.padStart(6, '0')}`,
      createdAt,
      paidAt,
      orderStatus: fixture.status,
      paymentStatus: paidAt ? 'paid' : 'unpaid',
      paymentMethod: fixture.method,
      shippingAddress: {
        recipientName: fixture.name,
        phone: `09000000${String(index + 1).padStart(2, '0')}`,
        addressLine: `${20 + index} Đường số ${index % 4 + 1}, TP. Hồ Chí Minh`,
      },
      note: index % 3 === 0 ? 'Gọi trước khi giao hàng.' : null,
      items,
      subtotal,
      shippingFee,
      couponCode: discountAmount > 0 ? 'GIAM100K' : null,
      discountAmount,
      totalAmount: subtotal - discountAmount + shippingFee,
      currency: 'VND',
      history,
    }
  })
}

export function readAdminOrders() {
  try {
    const stored = JSON.parse(localStorage.getItem(adminOrdersStorageKey))
    if (Array.isArray(stored) && stored.length > 0 && stored.every((order) => (
      typeof order?.orderId === 'string' &&
      typeof order.orderNumber === 'string' &&
      Object.hasOwn(orderStatuses, order.orderStatus) &&
      Object.hasOwn(paymentStatuses, order.paymentStatus) &&
      Number.isFinite(Date.parse(order.createdAt)) &&
      (!order.paidAt || Number.isFinite(Date.parse(order.paidAt))) &&
      Number.isFinite(order.totalAmount) &&
      order.shippingAddress &&
      Array.isArray(order.items) &&
      Array.isArray(order.history)
    ))) return stored
  } catch {
    // Use the demo dataset when storage is unavailable or invalid.
  }

  const orders = buildDemoOrders()
  try {
    localStorage.setItem(adminOrdersStorageKey, JSON.stringify(orders))
  } catch {
    // The demo is still readable in a browser with storage disabled.
  }
  return orders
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

export async function updateAdminOrder(orderId, expectedOrderStatus, nextStatus) {
  function apply() {
    const orders = readAdminOrders()
    const order = orders.find((entry) => entry.orderId === orderId)
    if (!order || order.orderStatus !== expectedOrderStatus) {
      return { orders, error: 'Trạng thái đơn đã thay đổi. Hãy kiểm tra thông tin mới trước khi thử lại.' }
    }
    if (!availableOrderActions(order).some(({ status }) => status === nextStatus)) {
      return { orders, error: 'Thao tác này không phù hợp với trạng thái hiện tại của đơn.' }
    }

    const at = new Date().toISOString()
    const collectsCod = nextStatus === 'delivered' && order.paymentMethod === 'cod' && order.paymentStatus === 'unpaid'
    const updated = {
      ...order,
      orderStatus: nextStatus,
      paymentStatus: collectsCod ? 'paid' : order.paymentStatus,
      paidAt: collectsCod ? at : order.paidAt,
      history: [...order.history, { status: nextStatus, at }],
    }
    const next = orders.map((entry) => entry.orderId === orderId ? updated : entry)
    localStorage.setItem(adminOrdersStorageKey, JSON.stringify(next))
    return { orders: next, updated }
  }

  return navigator.locks ? navigator.locks.request(adminOrdersStorageKey, apply) : apply()
}

export function summarizeAdminOrders(orders, from, to) {
  const revenueByDay = []
  for (let date = from; date <= to; date = addCalendarDays(date, 1)) revenueByDay.push({ date, revenue: 0 })
  const rowsByDate = new Map(revenueByDay.map((row) => [row.date, row]))
  const products = new Map()
  let orderCount = 0
  let paidOrderCount = 0
  let revenue = 0

  for (const order of orders) {
    if (rowsByDate.has(vietnamDate(order.createdAt))) orderCount += 1
    if (!order.paidAt || order.paymentStatus !== 'paid' || order.orderStatus === 'cancelled') continue
    const row = rowsByDate.get(vietnamDate(order.paidAt))
    if (!row) continue

    const amount = order.totalAmount - order.shippingFee
    row.revenue += amount
    revenue += amount
    paidOrderCount += 1
    for (const { productId, productName, quantity, image } of order.items) {
      const product = products.get(productId) ?? { productId, productName, image, quantitySold: 0 }
      product.quantitySold += quantity
      products.set(productId, product)
    }
  }

  const topProducts = [...products.values()]
    .sort((a, b) => b.quantitySold - a.quantitySold || a.productId.localeCompare(b.productId, 'vi'))
    .slice(0, 5)
  return { orderCount, paidOrderCount, revenue, revenueByDay, topProducts }
}
