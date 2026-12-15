import { sampleProducts } from './products'
import { CATALOG_PRODUCTS } from './catalogData'

const storageKey = 'mach_cart_v1'
const productsByCartId = new Map([
  ...sampleProducts.map((product) => [product.id, product]),
  ...CATALOG_PRODUCTS.flatMap((product) =>
    product.variants.map((variant) => [
      String(variant.id),
      {
        id: String(variant.id),
        name: product.name,
        image: product.thumbnailUrl,
        variant: variant.name,
        price: variant.price,
        stock: variant.stockQuantity,
      },
    ]),
  ),
])

function normalizeCartId(id) {
  return typeof id === 'number' ? String(id) : id
}

export function readCart() {
  try {
    const stored = JSON.parse(localStorage.getItem(storageKey))
    if (!Array.isArray(stored)) return []

    const byProduct = new Map()
    for (const item of stored) {
      const product = productsByCartId.get(normalizeCartId(item?.id))
      if (!product || !Number.isSafeInteger(item.quantity) || item.quantity < 1) continue
      const quantity = Math.min(item.quantity, product.stock)
      if (quantity > 0) byProduct.set(product.id, { ...product, quantity })
    }
    return [...byProduct.values()]
  } catch {
    return []
  }
}

export function writeCart(items) {
  try {
    localStorage.setItem(storageKey, JSON.stringify(items.map(({ id, quantity }) => ({ id, quantity }))))
  } catch {
    // Keep the current session usable when the browser cannot persist the cart.
  }
}

export function updateCart(items, { type, id, delta, quantity = 1 }) {
  const cartId = normalizeCartId(id)
  const current = items.find((item) => item.id === cartId)
  if (type === 'remove') return items.filter((item) => item.id !== cartId)

  const product = productsByCartId.get(cartId)
  if (!product || product.stock < 1) return items
  const addQty = Number.isSafeInteger(quantity) && quantity > 0 ? quantity : 1
  if (!current) {
    return type === 'add'
      ? [...items, { ...product, quantity: Math.min(addQty, product.stock) }]
      : items
  }

  const change = type === 'add' ? addQty : delta
  const nextQuantity = Math.max(1, Math.min(product.stock, current.quantity + change))
  if (nextQuantity === current.quantity) return items
  return items.map((item) => (item.id === cartId ? { ...item, quantity: nextQuantity } : item))
}
