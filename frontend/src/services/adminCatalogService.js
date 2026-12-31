import { apiClient } from '../api/client'
import { parseProductDimensions } from '../utils/productDimensions'

function parseProductDetail(data) {
  return data && { ...data, dimensions: parseProductDimensions(data.dimensions) }
}

export function extractAdminCatalogError(error, fallback = 'Không thể thực hiện thao tác. Vui lòng thử lại.') {
  const data = error?.response?.data
  if (data?.errors && typeof data.errors === 'object') {
    const messages = Object.values(data.errors)
      .flatMap((entry) => (Array.isArray(entry) ? entry : [entry]))
      .map((item) => String(item).trim())
      .filter(Boolean)
    if (messages.length > 0) return messages.join(' ')
  }

  if (typeof data?.detail === 'string' && data.detail.trim()) return data.detail.trim()
  if (typeof data?.message === 'string' && data.message.trim()) return data.message.trim()
  if (typeof data?.title === 'string' && data.title.trim()) return data.title.trim()

  const status = error?.response?.status
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
  if (status === 403) return 'Bạn không có quyền quản trị để thực hiện thao tác này.'
  if (status === 404) return 'Không tìm thấy dữ liệu trên máy chủ.'
  if (status === 409) return 'Dữ liệu bị xung đột hoặc đang được sử dụng.'
  if (!error?.response) return 'Không thể kết nối máy chủ API. Vui lòng kiểm tra backend và thử lại.'
  return fallback
}

// ===================== DANH MỤC =====================

export async function fetchAdminCategories(signal) {
  const { data } = await apiClient.get('/admin/categories', { signal })
  return Array.isArray(data) ? data : []
}

export async function createAdminCategory({ name, slug, parentId, isActive }) {
  const { data } = await apiClient.post('/admin/categories', {
    name: String(name ?? '').trim(),
    slug: slug?.trim() || null,
    parentId: parentId ? Number(parentId) : null,
    isActive: Boolean(isActive),
  })
  return data
}

export async function updateAdminCategory(id, { name, slug, parentId, isActive }) {
  const { data } = await apiClient.put(`/admin/categories/${id}`, {
    name: String(name ?? '').trim(),
    slug: slug?.trim() || null,
    parentId: parentId ? Number(parentId) : null,
    isActive: Boolean(isActive),
  })
  return data
}

export async function deleteAdminCategory(id) {
  await apiClient.delete(`/admin/categories/${id}`)
}

// ===================== THƯƠNG HIỆU =====================

export async function fetchAdminBrands(signal) {
  const { data } = await apiClient.get('/admin/brands', { signal })
  return Array.isArray(data) ? data : []
}

export async function createAdminBrand({ name, slug, logoUrl }) {
  const { data } = await apiClient.post('/admin/brands', {
    name: String(name ?? '').trim(),
    slug: slug?.trim() || null,
    logoUrl: logoUrl?.trim() || null,
  })
  return data
}

export async function updateAdminBrand(id, { name, slug, logoUrl }) {
  const { data } = await apiClient.put(`/admin/brands/${id}`, {
    name: String(name ?? '').trim(),
    slug: slug?.trim() || null,
    logoUrl: logoUrl?.trim() || null,
  })
  return data
}

export async function deleteAdminBrand(id) {
  await apiClient.delete(`/admin/brands/${id}`)
}

// ===================== SẢN PHẨM =====================

export async function fetchAdminProducts({ q, categoryId, brandId, isActive, page = 1, pageSize = 15 } = {}, signal) {
  const params = { page, pageSize }
  if (typeof q === 'string' && q.trim()) params.q = q.trim()
  if (categoryId !== undefined && categoryId !== null && categoryId !== '' && categoryId !== 'all') {
    params.categoryId = Number(categoryId)
  }
  if (brandId !== undefined && brandId !== null && brandId !== '' && brandId !== 'all') {
    params.brandId = Number(brandId)
  }
  if (isActive === true || isActive === false) {
    params.isActive = isActive
  } else if (isActive === 'true' || isActive === 'false') {
    params.isActive = isActive === 'true'
  }

  const { data } = await apiClient.get('/admin/products', { params, signal })
  const safePageSize = Number(data?.pageSize || pageSize || 15)
  const totalCount = Number(data?.totalCount ?? 0)
  return {
    page: Number(data?.page ?? page),
    pageSize: safePageSize,
    totalCount,
    totalPages: Math.max(1, Math.ceil(totalCount / safePageSize)),
    items: Array.isArray(data?.items) ? data.items : [],
  }
}

export async function fetchAdminProductDetail(id, signal) {
  const { data } = await apiClient.get(`/admin/products/${id}`, { signal })
  return parseProductDetail(data)
}

export async function createAdminProduct(payload) {
  const { data } = await apiClient.post('/admin/products', payload)
  return parseProductDetail(data)
}

export async function updateAdminProduct(id, payload) {
  const { data } = await apiClient.put(`/admin/products/${id}`, payload)
  return parseProductDetail(data)
}

export async function updateAdminProductStatus(id, isActive) {
  const { data } = await apiClient.patch(`/admin/products/${id}/status`, { isActive: Boolean(isActive) })
  return data
}

export async function deleteAdminProduct(id) {
  await apiClient.delete(`/admin/products/${id}`)
}

// ===================== BIẾN THỂ =====================

export async function addAdminVariant(productId, payload) {
  const { data } = await apiClient.post(`/admin/products/${productId}/variants`, payload)
  return data
}

export async function updateAdminVariant(productId, variantId, payload) {
  const { data } = await apiClient.put(`/admin/products/${productId}/variants/${variantId}`, payload)
  return data
}

export async function deleteAdminVariant(productId, variantId) {
  await apiClient.delete(`/admin/products/${productId}/variants/${variantId}`)
}

// ===================== HÌNH ẢNH =====================

export async function uploadProductImages(productId, files) {
  const formData = new FormData()
  for (const file of files) {
    formData.append('files', file)
  }
  const { data } = await apiClient.post(`/admin/products/${productId}/images`, formData, {
    headers: { 'Content-Type': undefined },
  })
  return Array.isArray(data) ? data : []
}

export async function deleteProductImage(productId, imageId) {
  await apiClient.delete(`/admin/products/${productId}/images/${imageId}`)
}

export async function setProductThumbnail(productId, imageId) {
  const { data } = await apiClient.put(`/admin/products/${productId}/images/${imageId}/thumbnail`)
  return data
}

export async function uploadSingleImage(folder, file) {
  const formData = new FormData()
  formData.append('file', file)
  const { data } = await apiClient.post('/admin/uploads/images', formData, {
    params: { folder },
    headers: { 'Content-Type': undefined },
  })
  return data
}
