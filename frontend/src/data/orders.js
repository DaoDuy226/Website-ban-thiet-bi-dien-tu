const orderKeyPrefixes = { cod: 'mach_cod_order_v1:', vnpay: 'mach_vnpay_order_v1:' }
export const checkoutCoupon = { code: 'GIAM100K', minimum: 10000000, amount: 100000 }
const paymentLifetime = 15 * 60 * 1000
const mockOutcomes = ['succeeded', 'failed', 'cancelled', 'expired']
const moneyFormat = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' })
const dateFormat = new Intl.DateTimeFormat('vi-VN', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'Asia/Ho_Chi_Minh',
})

export const formatMoney = (amount) => moneyFormat.format(amount)
export const formatOrderDate = (timestamp) => dateFormat.format(new Date(timestamp))

export function validateCoupon(value, subtotal) {
  const code = value.trim().toUpperCase()
  if (!code) return { error: 'Nhập mã giảm giá.' }
  if (code === 'HETHAN100K') return { error: 'Mã giảm giá đã hết hạn.' }
  if (code !== checkoutCoupon.code) return { error: 'Mã giảm giá không hợp lệ.' }
  if (subtotal < checkoutCoupon.minimum) return { error: `Mã này áp dụng cho tạm tính từ ${formatMoney(checkoutCoupon.minimum)}.` }
  return { code, discountAmount: checkoutCoupon.amount }
}

export function getOrderTotals(items, couponCode = '') {
  const subtotal = items.reduce((total, item) => total + item.lineTotal, 0)
  const shippingFee = subtotal > 0 && subtotal < 500000 ? 30000 : 0
  const coupon = validateCoupon(couponCode, subtotal)
  const discountAmount = coupon.discountAmount ?? 0
  return { subtotal, shippingFee, couponCode: coupon.code ?? null, discountAmount, totalAmount: subtotal + shippingFee - discountAmount }
}

export function toOrderItems(cartItems) {
  return cartItems.map(({ id, name, variant, price, quantity, image }) => ({
    productId: id,
    productName: name,
    variantName: variant,
    unitPrice: price,
    quantity,
    lineTotal: price * quantity,
    image,
  }))
}

function createId() {
  const randomBytes = crypto.getRandomValues(new Uint8Array(6))
  return Array.from(randomBytes, (byte) => byte.toString(16).padStart(2, '0')).join('')
}

function createPayment(amount) {
  const now = Date.now()
  return {
    paymentId: createId(),
    status: 'pending',
    amount,
    currency: 'VND',
    createdAt: new Date(now).toISOString(),
    expiresAt: new Date(now + paymentLifetime).toISOString(),
    paidAt: null,
  }
}

function writeOrder(order) {
  localStorage.setItem(orderKeyPrefixes[order.paymentMethod] + order.orderId, JSON.stringify(order))
}

export function saveOrder(items, shippingAddress, note, { paymentMethod, couponCode }) {
  if (items.length === 0) throw new Error('The cart is empty.')

  const orderId = createId()
  const totals = getOrderTotals(items, couponCode)
  const isVnpay = paymentMethod === 'vnpay'
  const order = {
    orderId,
    orderNumber: `DH${orderId.toUpperCase()}`,
    createdAt: new Date().toISOString(),
    orderStatus: isVnpay ? 'pending_payment' : 'pending_confirmation',
    paymentMethod,
    paymentStatus: 'unpaid',
    currency: 'VND',
    shippingAddress,
    note: note || null,
    items,
    ...totals,
  }
  if (isVnpay) order.payments = [createPayment(totals.totalAmount)]
  writeOrder(order)
  return order
}

export function readOrder(orderId) {
  try {
    const stored = localStorage.getItem(orderKeyPrefixes.cod + orderId)
      ?? localStorage.getItem(orderKeyPrefixes.vnpay + orderId)
    const order = JSON.parse(stored)
    const address = order?.shippingAddress
    if (
      order?.orderId === orderId &&
      typeof order.orderNumber === 'string' &&
      Number.isFinite(Date.parse(order.createdAt)) &&
      typeof address?.recipientName === 'string' &&
      typeof address.phone === 'string' &&
      typeof address.addressLine === 'string' &&
      Array.isArray(order.items) &&
      order.items.length > 0 &&
      order.items.every((item) => typeof item?.productId === 'string' && typeof item.productName === 'string') &&
      (order.paymentMethod === 'cod' || (order.paymentMethod === 'vnpay' && Array.isArray(order.payments) &&
        order.payments.length > 0 && order.payments.every((payment) => typeof payment?.paymentId === 'string'))) &&
      Number.isFinite(order.totalAmount)
    ) return order
  } catch {
    // An unreadable record is unavailable in this browser.
  }
  return null
}

export function readOrders() {
  try {
    const prefixes = Object.values(orderKeyPrefixes)
    return Object.keys(localStorage)
      .map((key) => {
        const prefix = prefixes.find((candidate) => key.startsWith(candidate))
        return prefix ? key.slice(prefix.length) : null
      })
      .filter(Boolean)
      .map(readOrder)
      .filter(Boolean)
      .sort((first, second) => second.createdAt.localeCompare(first.createdAt))
  } catch {
    return []
  }
}

export function getPaymentStatus(payment) {
  return payment.status === 'pending' && Date.parse(payment.expiresAt) <= Date.now() ? 'expired' : payment.status
}

export function getLatestPayment(order) {
  return order?.payments?.at(-1)
}

async function withPaymentLock(orderId, operation) {
  return navigator.locks
    ? navigator.locks.request(`mach-vnpay-${orderId}`, operation)
    : operation()
}

export function beginMockPayment(orderId) {
  return withPaymentLock(orderId, () => {
    const order = readOrder(orderId)
    if (order?.paymentMethod !== 'vnpay' || order.orderStatus !== 'pending_payment' || order.paymentStatus !== 'unpaid') {
      throw new Error('This order cannot be paid.')
    }
    const latest = getLatestPayment(order)
    if (latest && getPaymentStatus(latest) === 'pending') return latest
    const payment = createPayment(order.totalAmount)
    writeOrder({ ...order, payments: [...order.payments, payment] })
    return payment
  })
}

export function resolveMockPayment(orderId, paymentId, outcome) {
  return withPaymentLock(orderId, () => {
    const order = readOrder(orderId)
    if (order?.paymentMethod !== 'vnpay' || order.orderStatus !== 'pending_payment' || order.paymentStatus !== 'unpaid') return
    const latest = getLatestPayment(order)
    if (latest?.paymentId !== paymentId || getPaymentStatus(latest) !== 'pending' || !mockOutcomes.includes(outcome)) return

    const paid = outcome === 'succeeded'
    const finishedAt = new Date().toISOString()
    const paidAt = paid ? finishedAt : null
    const payment = { ...latest, status: outcome, paidAt, finishedAt }
    writeOrder({
      ...order,
      orderStatus: paid ? 'pending_confirmation' : order.orderStatus,
      paymentStatus: paid ? 'paid' : order.paymentStatus,
      paidAt,
      payments: [...order.payments.slice(0, -1), payment],
    })
  })
}
