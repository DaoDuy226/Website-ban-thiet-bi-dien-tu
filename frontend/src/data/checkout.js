const cartConflicts = [
  'CART_CHANGED', 'CART_EMPTY', 'PRODUCT_UNAVAILABLE', 'INSUFFICIENT_STOCK',
  'CHECKOUT_CHANGED', 'PRICE_CHANGED', 'FLASH_SALE_CHANGED',
]

export function needsCheckoutRefresh(code) {
  return cartConflicts.includes(code)
}
