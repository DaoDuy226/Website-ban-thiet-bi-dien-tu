const moneyFormat = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' })
const dateFormat = new Intl.DateTimeFormat('vi-VN', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'Asia/Ho_Chi_Minh',
})

export const formatMoney = (amount) => moneyFormat.format(amount)
export const formatOrderDate = (timestamp) => dateFormat.format(new Date(timestamp))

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
