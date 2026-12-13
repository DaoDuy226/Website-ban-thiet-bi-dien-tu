import { apiClient } from '../api/client'
import {
  CATALOG_BRANDS,
  CATALOG_CATEGORIES,
  CATALOG_PRODUCTS,
  PAGE_SIZE_OPTIONS,
  PRICE_BOUNDS,
  SORT_OPTIONS,
} from '../data/catalogData'
import { calcDiscountPercent, normalizeVietnamese } from '../utils/formatters'

const VALID_SORT_VALUES = new Set(SORT_OPTIONS.map((item) => item.value))
const VALID_PAGE_SIZES = new Set(PAGE_SIZE_OPTIONS)

function parseCsvParam(value) {
  if (!value) return []
  return value
    .split(',')
    .map((item) => item.trim())
    .filter(Boolean)
}

function clampPrice(value, fallback) {
  if (value === null || value === '') return fallback
  const parsed = Number(value)
  if (!Number.isFinite(parsed)) return fallback
  return Math.min(PRICE_BOUNDS.max, Math.max(PRICE_BOUNDS.min, parsed))
}

export function getDefaultFilters(categorySlug = 'all') {
  return {
    q: '',
    category: categorySlug || 'all',
    brands: [],
    minPrice: PRICE_BOUNDS.min,
    maxPrice: PRICE_BOUNDS.max,
    ram: [],
    storage: [],
    refreshRate: [],
    connectivity: [],
    inStock: false,
    sort: 'featured',
    page: 1,
    pageSize: 9,
    view: 'grid',
  }
}

/**
 * Đọc và chuẩn hóa trạng thái bộ lọc/sắp xếp/phân trang từ URLSearchParams.
 */
export function parseCatalogSearchParams(searchParams, routeCategorySlug) {
  const categoryParam = routeCategorySlug || searchParams.get('category') || 'all'
  const minPrice = clampPrice(searchParams.get('minPrice'), PRICE_BOUNDS.min)
  const rawMax = clampPrice(searchParams.get('maxPrice'), PRICE_BOUNDS.max)
  const maxPrice = Math.max(minPrice, rawMax)

  const sortParam = searchParams.get('sort') || 'featured'
  const pageParam = Math.max(1, Number.parseInt(searchParams.get('page') || '1', 10) || 1)
  const sizeParam = Number.parseInt(searchParams.get('pageSize') || '9', 10)
  const viewParam = searchParams.get('view') === 'list' ? 'list' : 'grid'

  return {
    q: searchParams.get('q') || '',
    category: categoryParam,
    brands: parseCsvParam(searchParams.get('brands')),
    minPrice,
    maxPrice,
    ram: parseCsvParam(searchParams.get('ram')),
    storage: parseCsvParam(searchParams.get('storage')),
    refreshRate: parseCsvParam(searchParams.get('refreshRate')),
    connectivity: parseCsvParam(searchParams.get('connectivity')),
    inStock: searchParams.get('inStock') === '1',
    sort: VALID_SORT_VALUES.has(sortParam) ? sortParam : 'featured',
    page: pageParam,
    pageSize: VALID_PAGE_SIZES.has(sizeParam) ? sizeParam : 9,
    view: viewParam,
  }
}

/**
 * Tạo URLSearchParams gọn nhẹ (bỏ các giá trị mặc định) để URL luôn sạch sẽ.
 */
export function buildCatalogSearchParams(filters, omitCategory = false) {
  const params = new URLSearchParams()
  if (filters.q.trim()) params.set('q', filters.q.trim())
  if (!omitCategory && filters.category && filters.category !== 'all') {
    params.set('category', filters.category)
  }
  if (filters.brands.length) params.set('brands', filters.brands.join(','))
  if (filters.minPrice > PRICE_BOUNDS.min) params.set('minPrice', String(filters.minPrice))
  if (filters.maxPrice < PRICE_BOUNDS.max) params.set('maxPrice', String(filters.maxPrice))
  if (filters.ram.length) params.set('ram', filters.ram.join(','))
  if (filters.storage.length) params.set('storage', filters.storage.join(','))
  if (filters.refreshRate.length) params.set('refreshRate', filters.refreshRate.join(','))
  if (filters.connectivity.length) params.set('connectivity', filters.connectivity.join(','))
  if (filters.inStock) params.set('inStock', '1')
  if (filters.sort !== 'featured') params.set('sort', filters.sort)
  if (filters.page > 1) params.set('page', String(filters.page))
  if (filters.pageSize !== 9) params.set('pageSize', String(filters.pageSize))
  if (filters.view === 'list') params.set('view', 'list')
  return params
}

function getMatchingVariants(product, filters) {
  return product.variants.filter((variant) => {
    if (variant.price < filters.minPrice || variant.price > filters.maxPrice) {
      return false
    }
    if (filters.storage.length > 0) {
      const candidateStorage = variant.storage || product.specifications.storage
      if (!candidateStorage || !filters.storage.includes(candidateStorage)) {
        return false
      }
    }
    if (filters.inStock && variant.stockQuantity <= 0) {
      return false
    }
    return true
  })
}

function pickDefaultVariant(product, filters) {
  const matching = getMatchingVariants(product, filters)
  const pool = matching.length > 0 ? matching : product.variants
  return pool.find((variant) => variant.stockQuantity > 0) || pool[0]
}

function getEffectiveMinPrice(product, filters) {
  const matching = getMatchingVariants(product, filters)
  const pool = matching.length > 0 ? matching : product.variants
  return Math.min(...pool.map((variant) => variant.price))
}

function getEffectiveMaxDiscount(product, filters) {
  const matching = getMatchingVariants(product, filters)
  const pool = matching.length > 0 ? matching : product.variants
  return Math.max(
    0,
    ...pool.map((variant) => calcDiscountPercent(variant.price, variant.originalPrice) || 0),
  )
}

function matchesProduct(product, filters, options = {}) {
  const { ignoreCategory = false, ignoreBrands = false } = options
  const query = normalizeVietnamese(filters.q)
  if (query) {
    const haystack = normalizeVietnamese(
      [
        product.name,
        product.brandName,
        product.categoryName,
        product.shortDescription,
        product.specifications.chip,
        product.specifications.screen,
        product.specifications.ram,
        product.specifications.storage,
        ...product.variants.map((variant) => `${variant.name} ${variant.sku}`),
      ]
        .filter(Boolean)
        .join(' '),
    )
    if (!haystack.includes(query)) return false
  }

  if (!ignoreCategory && filters.category && filters.category !== 'all') {
    if (product.categorySlug !== filters.category) return false
  }

  if (!ignoreBrands && filters.brands.length > 0) {
    if (!filters.brands.includes(product.brandSlug)) return false
  }

  if (filters.ram.length > 0) {
    if (!product.specifications.ram || !filters.ram.includes(product.specifications.ram)) {
      return false
    }
  }

  if (filters.refreshRate.length > 0) {
    if (
      !product.specifications.refreshRate ||
      !filters.refreshRate.includes(product.specifications.refreshRate)
    ) {
      return false
    }
  }

  if (filters.connectivity.length > 0) {
    const supported = product.specifications.connectivity || []
    const matchedConnectivity = filters.connectivity.some((item) => supported.includes(item))
    if (!matchedConnectivity) return false
  }

  return getMatchingVariants(product, filters).length > 0
}

function sortProducts(list, filters) {
  const copy = [...list]
  switch (filters.sort) {
    case 'price-asc':
      return copy.sort((a, b) => getEffectiveMinPrice(a, filters) - getEffectiveMinPrice(b, filters))
    case 'price-desc':
      return copy.sort((a, b) => getEffectiveMinPrice(b, filters) - getEffectiveMinPrice(a, filters))
    case 'newest':
      return copy.sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt))
    case 'rating-desc':
      return copy.sort((a, b) => b.rating - a.rating || b.reviewCount - a.reviewCount)
    case 'discount-desc':
      return copy.sort(
        (a, b) => getEffectiveMaxDiscount(b, filters) - getEffectiveMaxDiscount(a, filters),
      )
    case 'featured':
    default:
      return copy.sort(
        (a, b) =>
          Number(b.isFeatured) - Number(a.isFeatured) ||
          b.soldCount - a.soldCount ||
          b.rating - a.rating,
      )
  }
}

/**
 * Truy vấn lọc, tính facets đếm số lượng, sắp xếp và phân trang trên dữ liệu mẫu.
 */
export function queryCatalogProducts(filters) {
  const filtered = CATALOG_PRODUCTS.filter((product) => matchesProduct(product, filters))
  const sorted = sortProducts(filtered, filters)

  const totalItems = sorted.length
  const totalPages = Math.max(1, Math.ceil(totalItems / filters.pageSize))
  const safePage = Math.min(Math.max(1, filters.page), totalPages)
  const startOffset = (safePage - 1) * filters.pageSize
  const items = sorted.slice(startOffset, startOffset + filters.pageSize).map((product) => {
    const variants = getMatchingVariants(product, filters)
    return {
      ...product,
      variants,
      defaultVariant: pickDefaultVariant(product, filters),
    }
  })

  const categoryCounts = { all: 0 }
  for (const cat of CATALOG_CATEGORIES) categoryCounts[cat.slug] = 0
  for (const product of CATALOG_PRODUCTS) {
    if (matchesProduct(product, filters, { ignoreCategory: true })) {
      categoryCounts.all += 1
      categoryCounts[product.categorySlug] = (categoryCounts[product.categorySlug] || 0) + 1
    }
  }

  const brandCounts = {}
  for (const brand of CATALOG_BRANDS) brandCounts[brand.slug] = 0
  for (const product of CATALOG_PRODUCTS) {
    if (matchesProduct(product, filters, { ignoreBrands: true })) {
      brandCounts[product.brandSlug] = (brandCounts[product.brandSlug] || 0) + 1
    }
  }

  return {
    items,
    totalItems,
    totalPages,
    page: safePage,
    pageSize: filters.pageSize,
    startIndex: totalItems === 0 ? 0 : startOffset + 1,
    endIndex: Math.min(totalItems, startOffset + items.length),
    facets: {
      categories: categoryCounts,
      brands: brandCounts,
    },
  }
}

/**
 * Điểm tích hợp API thật (`GET /api/products`) khi nhóm ghép nối ở mốc 2026-12-14.
 */
export async function fetchCatalogFromApi(filters) {
  const params = Object.fromEntries(buildCatalogSearchParams(filters).entries())
  const { data } = await apiClient.get('/products', { params })
  return data
}
