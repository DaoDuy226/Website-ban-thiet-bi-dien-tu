const cartConflicts = [
  'CART_CHANGED', 'CART_EMPTY', 'PRODUCT_UNAVAILABLE', 'INSUFFICIENT_STOCK',
  'CHECKOUT_CHANGED', 'PRICE_CHANGED', 'FLASH_SALE_CHANGED',
]

export function needsCheckoutRefresh(code) {
  return cartConflicts.includes(code)
}

export function checkoutPreconditions(version, total, couponCode) {
  if (!version || !Number.isSafeInteger(total) || total < 0) return null
  return { cartVersion: version, expectedTotalAmount: total, couponCode: couponCode ?? null }
}

export function checkoutAccessError(status) {
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại để thanh toán.'
  if (status === 403) return 'Chỉ tài khoản khách hàng mới có thể đặt hàng.'
  return ''
}
