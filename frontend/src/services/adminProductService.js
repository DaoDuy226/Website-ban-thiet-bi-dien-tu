import { apiClient, getAccessToken } from '../api/client'
import { CATALOG_BRANDS, CATALOG_CATEGORIES, CATALOG_PRODUCTS } from '../data/catalogData'

const ADMIN_PRODUCTS_STORAGE_KEY = 'mach_admin_products_v1'

const DEFAULT_CATEGORIES = CATALOG_CATEGORIES.map((item, idx) => ({
  id: idx + 1,
  name: item.name,
  slug: item.slug,
}))

const DEFAULT_BRANDS = CATALOG_BRANDS.map((item, idx) => ({
  id: idx + 1,
  name: item.name,
  slug: item.slug,
}))

function toSlug(text) {
  return String(text || '')
    .trim()
    .toLowerCase()
    .replace(/đ/g, 'd')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}

function buildSeedAdminProducts() {
  const categoryIdBySlug = new Map(DEFAULT_CATEGORIES.map((c) => [c.slug, c.id]))
  const brandIdBySlug = new Map(DEFAULT_BRANDS.map((b) => [b.slug, b.id]))

  return CATALOG_PRODUCTS.map((product) => {
    const variants = product.variants.map((v) => ({
      id: v.id,
      name: v.name,
      sku: v.sku,
      color: v.color || '',
      storage: v.storage || '',
      price: Number(v.price),
      originalPrice: v.originalPrice ? Number(v.originalPrice) : null,
      stockQuantity: Number(v.stockQuantity),
      imageUrl: v.imageUrl || null,
      isActive: true,
    }))
    const prices = variants.map((v) => v.price)
    return {
      id: product.id,
      name: product.name,
      slug: product.slug,
      categoryId: categoryIdBySlug.get(product.categorySlug) ?? 1,
      categoryName: product.categoryName,
      brandId: brandIdBySlug.get(product.brandSlug) ?? 1,
      brandName: product.brandName,
      shortDescription: product.shortDescription || '',
      description: product.shortDescription || '',
      specifications: product.specifications || {},
      thumbnailUrl: product.thumbnailUrl || '',
      isActive: true,
      hasOrders: product.id <= 2,
      totalStock: variants.reduce((sum, v) => sum + v.stockQuantity, 0),
      minPrice: prices.length ? Math.min(...prices) : 0,
      maxPrice: prices.length ? Math.max(...prices) : 0,
      variants,
    }
  })
}

function readLocalAdminProducts() {
  try {
    const raw = localStorage.getItem(ADMIN_PRODUCTS_STORAGE_KEY)
    if (raw) {
      const parsed = JSON.parse(raw)
      if (Array.isArray(parsed) && parsed.length > 0) return parsed
    }
  } catch {
    // Bỏ qua lỗi đọc storage
  }
  return buildSeedAdminProducts()
}

function writeLocalAdminProducts(items) {
  try {
    localStorage.setItem(ADMIN_PRODUCTS_STORAGE_KEY, JSON.stringify(items))
  } catch {
    // Bỏ qua nếu trình duyệt chặn storage
  }
}

function computeProductSummary(product) {
  const variants = Array.isArray(product.variants) ? product.variants : []
  const activePool = variants.filter((v) => v.isActive)
  const pool = activePool.length ? activePool : variants
  const prices = pool.map((v) => Number(v.price) || 0)
  return {
    ...product,
    totalStock: variants.reduce((sum, v) => sum + (Number(v.stockQuantity) || 0), 0),
    minPrice: prices.length ? Math.min(...prices) : 0,
    maxPrice: prices.length ? Math.max(...prices) : 0,
  }
}

function extractApiError(error, fallback) {
  const problem = error?.response?.data
  const fieldErrors = problem?.errors ? Object.values(problem.errors).flat().join(' ') : ''
  return fieldErrors || problem?.message || problem?.detail || fallback
}

export async function loadAdminCatalog() {
  const categories = DEFAULT_CATEGORIES
  const brands = DEFAULT_BRANDS

  try {
    const [catRes, brandRes] = await Promise.all([
      apiClient.get('/categories'),
      apiClient.get('/brands'),
    ])
    const apiCategories = Array.isArray(catRes.data) && catRes.data.length ? catRes.data : categories
    const apiBrands = Array.isArray(brandRes.data) && brandRes.data.length ? brandRes.data : brands

    if (!getAccessToken()) {
      return {
        source: 'local',
        reason: 'unauthenticated',
        products: readLocalAdminProducts(),
        categories: apiCategories,
        brands: apiBrands,
      }
    }

    const prodRes = await apiClient.get('/admin/products', { params: { page: 1, pageSize: 100 } })
    const items = Array.isArray(prodRes.data?.items) ? prodRes.data.items : []
    return {
      source: 'api',
      reason: null,
      products: items.map(computeProductSummary),
      categories: apiCategories,
      brands: apiBrands,
    }
  } catch (error) {
    const status = error?.response?.status
    if (status === 401 || status === 403) {
      return {
        source: 'local',
        reason: status === 401 ? 'unauthorized' : 'forbidden',
        errorMessage: extractApiError(
          error,
          status === 401
            ? 'Vui lòng đăng nhập tài khoản Admin để quản lý dữ liệu máy chủ.'
            : 'Tài khoản hiện tại không có quyền Admin — đang mở chế độ xem trước cục bộ.',
        ),
        products: readLocalAdminProducts(),
        categories,
        brands,
      }
    }
    return {
      source: 'local',
      reason: 'offline',
      products: readLocalAdminProducts(),
      categories,
      brands,
    }
  }
}

export async function saveAdminProduct({ editingId, payload, source, categories, brands }) {
  if (source === 'api') {
    try {
      const { data } = editingId
        ? await apiClient.put(`/admin/products/${editingId}`, payload)
        : await apiClient.post('/admin/products', payload)
      return { source: 'api', product: computeProductSummary(data) }
    } catch (error) {
      throw new Error(extractApiError(error, 'Không thể lưu sản phẩm lên máy chủ.'))
    }
  }

  const current = readLocalAdminProducts()
  const category = categories.find((c) => Number(c.id) === Number(payload.categoryId))
  const brand = brands.find((b) => Number(b.id) === Number(payload.brandId))
  const slug = payload.slug?.trim() || toSlug(payload.name)

  const duplicateSlug = current.some(
    (p) => p.slug === slug && Number(p.id) !== Number(editingId || 0),
  )
  if (duplicateSlug) {
    throw new Error(`Slug "${slug}" đã tồn tại ở sản phẩm khác.`)
  }

  const seenSkus = new Set()
  for (const v of payload.variants) {
    const skuKey = v.sku.trim().toUpperCase()
    if (seenSkus.has(skuKey)) {
      throw new Error(`Mã SKU "${v.sku}" bị trùng trong danh sách biến thể.`)
    }
    seenSkus.add(skuKey)
  }

  let nextId = Math.max(100, ...current.map((p) => Number(p.id) || 0)) + 1
  let nextVariantId =
    Math.max(
      1000,
      ...current.flatMap((p) => p.variants.map((v) => Number(v.id) || 0)),
    ) + 1

  const normalizedVariants = payload.variants.map((v) => ({
    id: v.id > 0 ? v.id : nextVariantId++,
    name: v.name.trim(),
    sku: v.sku.trim(),
    color: v.color?.trim() || '',
    storage: v.storage?.trim() || '',
    price: Number(v.price),
    originalPrice: v.originalPrice ? Number(v.originalPrice) : null,
    stockQuantity: Number(v.stockQuantity),
    imageUrl: v.imageUrl?.trim() || null,
    isActive: Boolean(v.isActive),
  }))

  let saved
  let nextList
  if (editingId) {
    nextList = current.map((item) => {
      if (Number(item.id) !== Number(editingId)) return item
      saved = computeProductSummary({
        ...item,
        name: payload.name.trim(),
        slug,
        categoryId: Number(payload.categoryId),
        categoryName: category?.name || item.categoryName,
        brandId: Number(payload.brandId),
        brandName: brand?.name || item.brandName,
        shortDescription: payload.shortDescription?.trim() || '',
        description: payload.description?.trim() || '',
        thumbnailUrl: payload.thumbnailUrl?.trim() || item.thumbnailUrl,
        isActive: Boolean(payload.isActive),
        variants: normalizedVariants,
      })
      return saved
    })
  } else {
    saved = computeProductSummary({
      id: nextId,
      name: payload.name.trim(),
      slug,
      categoryId: Number(payload.categoryId),
      categoryName: category?.name || 'Khác',
      brandId: Number(payload.brandId),
      brandName: brand?.name || 'Khác',
      shortDescription: payload.shortDescription?.trim() || '',
      description: payload.description?.trim() || '',
      specifications: {},
      thumbnailUrl: payload.thumbnailUrl?.trim() || '',
      isActive: Boolean(payload.isActive),
      hasOrders: false,
      variants: normalizedVariants,
    })
    nextList = [saved, ...current]
  }

  writeLocalAdminProducts(nextList)
  return { source: 'local', product: saved }
}

export async function toggleAdminProductActive({ product, source }) {
  const nextActive = !product.isActive
  if (source === 'api') {
    try {
      const { data } = await apiClient.patch(`/admin/products/${product.id}/status`, {
        isActive: nextActive,
      })
      return { source: 'api', product: computeProductSummary(data) }
    } catch (error) {
      throw new Error(extractApiError(error, 'Không thể đổi trạng thái hiển thị sản phẩm.'))
    }
  }

  const current = readLocalAdminProducts()
  let updated = null
  const nextList = current.map((item) => {
    if (Number(item.id) !== Number(product.id)) return item
    updated = { ...item, isActive: nextActive }
    return updated
  })
  writeLocalAdminProducts(nextList)
  return { source: 'local', product: updated }
}

export async function deleteAdminProduct({ product, source }) {
  if (source === 'api') {
    try {
      const { data } = await apiClient.delete(`/admin/products/${product.id}`)
      return data
    } catch (error) {
      throw new Error(extractApiError(error, 'Không thể xóa sản phẩm.'))
    }
  }

  const current = readLocalAdminProducts()
  if (product.hasOrders) {
    const nextList = current.map((item) =>
      Number(item.id) === Number(product.id)
        ? {
            ...item,
            isActive: false,
            variants: item.variants.map((v) => ({ ...v, isActive: false })),
          }
        : item,
    )
    writeLocalAdminProducts(nextList)
    return {
      id: product.id,
      deleted: false,
      softHidden: true,
      message: 'Sản phẩm đã có trong đơn hàng nên đã được ẩn (IsActive = false) thay vì xóa cứng.',
    }
  }

  const nextList = current.filter((item) => Number(item.id) !== Number(product.id))
  writeLocalAdminProducts(nextList)
  return {
    id: product.id,
    deleted: true,
    softHidden: false,
    message: 'Đã xóa sản phẩm cùng toàn bộ biến thể.',
  }
}
