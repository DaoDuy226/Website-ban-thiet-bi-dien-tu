export const WISHLIST_STORAGE_KEY = 'mach_wishlist'
export const COMPARE_STORAGE_KEY = 'mach_compare'
export const RECENT_SEARCH_STORAGE_KEY = 'mach_recent_searches'
export const STORAGE_SYNC_EVENT = 'mach:storage-updated'
export const MAX_COMPARE_ITEMS = 4
const MAX_RECENT_SEARCHES = 6

function readJsonArray(key) {
  try {
    const raw = localStorage.getItem(key)
    const parsed = raw ? JSON.parse(raw) : []
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

function writeJsonArray(key, items) {
  try {
    localStorage.setItem(key, JSON.stringify(items))
    window.dispatchEvent(new CustomEvent(STORAGE_SYNC_EVENT, { detail: { key } }))
  } catch {
    // Bỏ qua nếu trình duyệt chặn storage
  }
}

function getReferencePrice(product) {
  const prices = (product.variants || []).map((variant) => variant.price).filter(Number.isFinite)
  if (prices.length > 0) return Math.min(...prices)
  if (Number.isFinite(product.defaultVariant?.price)) return product.defaultVariant.price
  return Number.isFinite(product.minPrice) ? product.minPrice : 0
}

export function getWishlistItems() {
  return readJsonArray(WISHLIST_STORAGE_KEY)
}

export function setWishlistItems(items) {
  writeJsonArray(WISHLIST_STORAGE_KEY, items)
  return items
}

export function toggleWishlistItem(product) {
  const current = getWishlistItems()
  const exists = current.some((item) => item.id === product.id)
  if (exists) {
    const next = current.filter((item) => item.id !== product.id)
    writeJsonArray(WISHLIST_STORAGE_KEY, next)
    return { items: next, added: false }
  }
  const entry = {
    id: product.id,
    name: product.name,
    slug: product.slug,
    thumbnailUrl: product.thumbnailUrl || null,
    savedPrice: getReferencePrice(product),
    savedAt: new Date().toISOString(),
  }
  const next = [entry, ...current]
  writeJsonArray(WISHLIST_STORAGE_KEY, next)
  return { items: next, added: true }
}

export function removeWishlistItem(productId) {
  const next = getWishlistItems().filter((item) => item.id !== productId)
  writeJsonArray(WISHLIST_STORAGE_KEY, next)
  return next
}

export function clearWishlistItems() {
  writeJsonArray(WISHLIST_STORAGE_KEY, [])
  return []
}

export function getCompareItems() {
  return readJsonArray(COMPARE_STORAGE_KEY).slice(0, MAX_COMPARE_ITEMS)
}

export function setCompareItems(items) {
  const normalized = items.slice(0, MAX_COMPARE_ITEMS)
  writeJsonArray(COMPARE_STORAGE_KEY, normalized)
  return normalized
}

export function toggleCompareItem(product) {
  const current = getCompareItems()
  const exists = current.some((item) => item.id === product.id)
  if (exists) {
    const next = current.filter((item) => item.id !== product.id)
    writeJsonArray(COMPARE_STORAGE_KEY, next)
    return { items: next, added: false, limitReached: false }
  }
  if (current.length >= MAX_COMPARE_ITEMS) {
    return { items: current, added: false, limitReached: true }
  }
  const next = [...current, { id: product.id, name: product.name, slug: product.slug }]
  writeJsonArray(COMPARE_STORAGE_KEY, next)
  return { items: next, added: true, limitReached: false }
}

export function removeCompareItem(productId) {
  const next = getCompareItems().filter((item) => item.id !== productId)
  writeJsonArray(COMPARE_STORAGE_KEY, next)
  return next
}

export function clearCompareItems() {
  writeJsonArray(COMPARE_STORAGE_KEY, [])
  return []
}

export function getRecentSearches() {
  return readJsonArray(RECENT_SEARCH_STORAGE_KEY).filter((item) => typeof item === 'string' && item.trim())
}

export function addRecentSearch(term) {
  const trimmed = String(term ?? '').trim()
  if (!trimmed) return getRecentSearches()
  const current = getRecentSearches()
  const next = [
    trimmed,
    ...current.filter((item) => item.toLocaleLowerCase('vi') !== trimmed.toLocaleLowerCase('vi')),
  ].slice(0, MAX_RECENT_SEARCHES)
  writeJsonArray(RECENT_SEARCH_STORAGE_KEY, next)
  return next
}

export function clearRecentSearches() {
  writeJsonArray(RECENT_SEARCH_STORAGE_KEY, [])
  return []
}
