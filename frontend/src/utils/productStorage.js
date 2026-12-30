export const COMPARE_STORAGE_KEY = 'mach_compare'
export const RECENT_SEARCH_STORAGE_KEY = 'mach_recent_searches'
export const STORAGE_SYNC_EVENT = 'mach:storage-updated'
export const MAX_COMPARE_ITEMS = 4
const MAX_RECENT_SEARCHES = 6

if (typeof window !== 'undefined') {
  window.addEventListener('storage', ({ key }) => {
    if (key === null || key === COMPARE_STORAGE_KEY || key === RECENT_SEARCH_STORAGE_KEY) {
      window.dispatchEvent(new CustomEvent(STORAGE_SYNC_EVENT, { detail: { key } }))
    }
  })
}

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

export function normalizeCompareItems(items) {
  const byId = new Map()
  for (const item of items) {
    const id = Number(item?.id)
    if (!Number.isSafeInteger(id) || id <= 0) continue
    if (!byId.has(id)) {
      byId.set(id, {
        id,
        name: typeof item?.name === 'string' ? item.name.trim() : '',
        slug: typeof item?.slug === 'string' ? item.slug : '',
      })
    }
    if (byId.size === MAX_COMPARE_ITEMS) break
  }
  return [...byId.values()]
}

export function getCompareItems() {
  return normalizeCompareItems(readJsonArray(COMPARE_STORAGE_KEY))
}

export function setCompareItems(items) {
  const normalized = normalizeCompareItems(items)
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
