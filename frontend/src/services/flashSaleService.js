import { apiClient } from '../api/client'

function toSafeNumber(value, fallback = 0) {
  const numeric = Number(value)
  return Number.isFinite(numeric) ? numeric : fallback
}

function normalizeItem(raw) {
  const quantity = Math.max(0, Math.round(toSafeNumber(raw?.quantity, 0)))
  const soldCount = Math.max(0, Math.round(toSafeNumber(raw?.soldCount, 0)))
  const stockQuantity = Math.max(0, Math.round(toSafeNumber(raw?.stockQuantity, 0)))
  const remaining =
    raw?.remaining !== undefined && raw?.remaining !== null
      ? Math.max(0, Math.round(toSafeNumber(raw.remaining, 0)))
      : Math.max(0, Math.min(quantity - soldCount, stockQuantity))

  return {
    id: raw?.id,
    productId: raw?.productId ?? null,
    productName: raw?.productName ?? '',
    productSlug: raw?.productSlug ?? '',
    imageUrl: raw?.imageUrl ?? null,
    variantId: Number(raw?.variantId),
    variantName: raw?.variantName ?? '',
    sku: raw?.sku ?? '',
    originalPrice: toSafeNumber(raw?.originalPrice, 0),
    salePrice: toSafeNumber(raw?.salePrice, 0),
    discountPercent: Math.max(0, Math.round(toSafeNumber(raw?.discountPercent, 0))),
    quantity,
    soldCount,
    remaining,
    stockQuantity,
  }
}

function normalizePublicCampaign(raw) {
  return {
    id: raw?.id,
    name: raw?.name ?? 'Flash Sale',
    startsAt: raw?.startsAt,
    endsAt: raw?.endsAt,
    items: Array.isArray(raw?.items) ? raw.items.map(normalizeItem) : [],
  }
}

function normalizeSummary(raw) {
  return {
    id: raw?.id,
    name: raw?.name ?? 'Flash Sale',
    startsAt: raw?.startsAt,
    endsAt: raw?.endsAt,
    isActive: Boolean(raw?.isActive),
    status: raw?.status ?? 'inactive',
    itemCount: Math.max(0, Math.round(toSafeNumber(raw?.itemCount, 0))),
    totalQuantity: Math.max(0, Math.round(toSafeNumber(raw?.totalQuantity, 0))),
    totalSold: Math.max(0, Math.round(toSafeNumber(raw?.totalSold, 0))),
  }
}

function normalizeDetail(raw) {
  return {
    id: raw?.id,
    name: raw?.name ?? 'Flash Sale',
    startsAt: raw?.startsAt,
    endsAt: raw?.endsAt,
    isActive: Boolean(raw?.isActive),
    status: raw?.status ?? 'inactive',
    createdAt: raw?.createdAt ?? null,
    updatedAt: raw?.updatedAt ?? null,
    items: Array.isArray(raw?.items) ? raw.items.map(normalizeItem) : [],
  }
}

/**
 * Chuẩn hóa phản hồi GET /api/flash-sales/active -> { serverTime, clockOffsetMs, running, upcoming }.
 */
export function normalizeActiveFlashSalesResponse(data, clientNowMs = Date.now()) {
  const serverMs = Date.parse(data?.serverTime)
  const clockOffsetMs = Number.isFinite(serverMs) ? serverMs - clientNowMs : 0
  return {
    serverTime: data?.serverTime ?? null,
    clockOffsetMs,
    running: Array.isArray(data?.running) ? data.running.map(normalizePublicCampaign) : [],
    upcoming: Array.isArray(data?.upcoming) ? data.upcoming.map(normalizePublicCampaign) : [],
  }
}

/**
 * Tải danh sách Flash Sale đang diễn ra và sắp diễn ra cho trang chủ.
 */
export async function fetchActiveFlashSales(signal) {
  const { data } = await apiClient.get('/flash-sales/active', { signal })
  return normalizeActiveFlashSalesResponse(data)
}

/**
 * Tải danh sách tóm tắt Flash Sale có lọc trạng thái và phân trang (Admin / Marketing).
 */
export async function fetchAdminFlashSales({ status = 'all', page = 1, pageSize = 20 } = {}, signal) {
  const params = { page, pageSize }
  if (status && status !== 'all') params.status = status
  const { data } = await apiClient.get('/admin/flash-sales', { params, signal })
  const items = Array.isArray(data?.items) ? data.items.map(normalizeSummary) : []
  const resolvedPageSize = Math.max(1, Math.round(toSafeNumber(data?.pageSize, pageSize)))
  const totalCount = Math.max(0, Math.round(toSafeNumber(data?.totalCount, items.length)))
  const totalPages = Math.max(
    1,
    Math.round(toSafeNumber(data?.totalPages, Math.ceil(totalCount / resolvedPageSize))),
  )
  return {
    page: Math.max(1, Math.round(toSafeNumber(data?.page, page))),
    pageSize: resolvedPageSize,
    totalCount,
    totalPages,
    items,
  }
}

/**
 * Tải chi tiết một đợt Flash Sale kèm danh sách biến thể.
 */
export async function fetchAdminFlashSaleDetail(id, signal) {
  const { data } = await apiClient.get(`/admin/flash-sales/${id}`, { signal })
  return normalizeDetail(data)
}

/**
 * Tạo đợt Flash Sale mới (có thể kèm danh sách biến thể ban đầu).
 */
export async function createFlashSaleCampaign({ name, startsAt, endsAt, isActive = true, items = [] }) {
  const { data } = await apiClient.post('/admin/flash-sales', {
    name,
    startsAt,
    endsAt,
    isActive: Boolean(isActive),
    items: items.map((item) => ({
      variantId: Number(item.variantId),
      salePrice: Number(item.salePrice),
      quantity: Number(item.quantity),
    })),
  })
  return normalizeDetail(data)
}

/**
 * Cập nhật tên, thời gian và trạng thái đợt Flash Sale.
 */
export async function updateFlashSaleCampaign(id, { name, startsAt, endsAt, isActive }) {
  const { data } = await apiClient.put(`/admin/flash-sales/${id}`, {
    name,
    startsAt,
    endsAt,
    isActive: Boolean(isActive),
  })
  return normalizeDetail(data)
}

/**
 * Bật hoặc tắt nhanh một đợt Flash Sale.
 */
export async function setFlashSaleActive(id, isActive) {
  const { data } = await apiClient.put(`/admin/flash-sales/${id}/active`, {
    isActive: Boolean(isActive),
  })
  return normalizeDetail(data)
}

/**
 * Xóa một đợt Flash Sale (BE chặn 409 nếu đợt đã bán suất nào).
 */
export async function deleteFlashSaleCampaign(id) {
  await apiClient.delete(`/admin/flash-sales/${id}`)
}

/**
 * Thêm hoặc cập nhật một biến thể trong đợt Flash Sale.
 * Payload BE yêu cầu: { items: [{ variantId, salePrice, quantity }] }.
 */
export async function upsertFlashSaleItem(campaignId, { variantId, salePrice, quantity }) {
  const { data } = await apiClient.post(`/admin/flash-sales/${campaignId}/items`, {
    items: [
      {
        variantId: Number(variantId),
        salePrice: Number(salePrice),
        quantity: Number(quantity),
      },
    ],
  })
  return normalizeDetail(data)
}

/**
 * Cập nhật giá sale và số suất cho một biến thể trong đợt Flash Sale.
 */
export async function updateFlashSaleItem(campaignId, itemId, { salePrice, quantity }) {
  const { data } = await apiClient.put(`/admin/flash-sales/${campaignId}/items/${itemId}`, {
    salePrice: Number(salePrice),
    quantity: Number(quantity),
  })
  return normalizeDetail(data)
}

/**
 * Gỡ một biến thể khỏi đợt Flash Sale (BE chặn 409 nếu đã bán suất nào).
 */
export async function deleteFlashSaleItem(campaignId, itemId) {
  await apiClient.delete(`/admin/flash-sales/${campaignId}/items/${itemId}`)
}

/**
 * Tải danh sách sản phẩm công khai (kèm biến thể) cho picker.
 * Dùng GET /products để cả role Marketing và Admin đều truy cập được (không gọi /admin/products).
 */
export async function fetchCatalogProductsForPicker(signal) {
  const first = await apiClient.get('/products', { params: { page: 1, pageSize: 100 }, signal })
  const items = [...(first.data?.items ?? [])]
  const totalPages = Math.min(Number(first.data?.totalPages ?? 1), 10)

  for (let page = 2; page <= totalPages; page += 1) {
    if (signal?.aborted) break
    const next = await apiClient.get('/products', { params: { page, pageSize: 100 }, signal })
    items.push(...(next.data?.items ?? []))
  }
  return items
}
