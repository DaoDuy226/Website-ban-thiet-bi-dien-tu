const orderKeyPrefix = 'mach_cod_order_v1:'
const moneyFormat = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' })
const dateFormat = new Intl.DateTimeFormat('vi-VN', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'Asia/Ho_Chi_Minh',
})

export const formatMoney = (amount) => moneyFormat.format(amount)
export const formatOrderDate = (timestamp) => dateFormat.format(new Date(timestamp))

export function getOrderTotals(items) {
  const subtotal = items.reduce((total, item) => total + item.lineTotal, 0)
  const shippingFee = subtotal > 0 && subtotal < 500000 ? 30000 : 0
  return { subtotal, shippingFee, totalAmount: subtotal + shippingFee }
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

export function saveCodOrder(items, shippingAddress, note) {
  if (items.length === 0) throw new Error('The cart is empty.')

  const randomBytes = crypto.getRandomValues(new Uint8Array(6))
  const orderId = Array.from(randomBytes, (byte) => byte.toString(16).padStart(2, '0')).join('')
  const order = {
    orderId,
    orderNumber: `DH${orderId.toUpperCase()}`,
    createdAt: new Date().toISOString(),
    orderStatus: 'pending_confirmation',
    paymentMethod: 'cod',
    paymentStatus: 'unpaid',
    currency: 'VND',
    shippingAddress,
    note: note || null,
    items,
    ...getOrderTotals(items),
  }
  localStorage.setItem(orderKeyPrefix + orderId, JSON.stringify(order))
  return order
}

export function readOrder(orderId) {
  try {
    const order = JSON.parse(localStorage.getItem(orderKeyPrefix + orderId))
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
      Number.isFinite(order.totalAmount)
    ) return order
  } catch {
    // An unreadable record is unavailable in this browser.
  }
  return null
}

export function readOrders() {
  try {
    return Object.keys(localStorage)
      .filter((key) => key.startsWith(orderKeyPrefix))
      .map((key) => readOrder(key.slice(orderKeyPrefix.length)))
      .filter(Boolean)
      .sort((first, second) => second.createdAt.localeCompare(first.createdAt))
  } catch {
    return []
  }
}
