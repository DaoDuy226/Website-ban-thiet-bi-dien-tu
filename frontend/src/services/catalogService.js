import { apiClient } from '../api/client'
import {
  PAGE_SIZE_OPTIONS,
  PRICE_BOUNDS,
  SORT_OPTIONS,
} from '../data/catalogData'

const VALID_SORT_VALUES = new Set(SORT_OPTIONS.map((item) => item.value))
const VALID_PAGE_SIZES = new Set(PAGE_SIZE_OPTIONS)

function parseCsvParam(value) {
  if (!value) return []
  return value
    .split(',')
    .map((item) => item.trim())
    .filter(Boolean)
}

function parsePriceParam(value, fallback) {
  if (value === null || value === '') return fallback
  const parsed = Number(value)
  if (!Number.isFinite(parsed)) return fallback
  return Math.max(PRICE_BOUNDS.min, parsed)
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
  const rawMin = parsePriceParam(searchParams.get('minPrice'), PRICE_BOUNDS.min)
  const rawMax = parsePriceParam(searchParams.get('maxPrice'), PRICE_BOUNDS.max)
  const minPrice = Math.min(rawMin, rawMax)
  const maxPrice = Math.max(rawMin, rawMax)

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

export function buildCatalogApiQueryKey(filters) {
  const params = buildCatalogSearchParams(filters)
  params.delete('view')
  return params.toString()
}

export async function fetchCatalogFromApi(filters, signal) {
  const params = Object.fromEntries(buildCatalogSearchParams(filters).entries())
  delete params.view
  const { data } = await apiClient.get('/products', { params, signal })
  const startIndex = data.totalCount ? (data.page - 1) * data.pageSize + 1 : 0
  return {
    ...data,
    totalItems: data.totalCount,
    startIndex,
    endIndex: data.items.length ? startIndex + data.items.length - 1 : 0,
  }
}

export async function fetchCatalogOptions(signal) {
  const [categories, brands] = await Promise.all([
    apiClient.get('/categories', { signal }),
    apiClient.get('/brands', { signal }),
  ])
  return { categories: categories.data, brands: brands.data }
}
