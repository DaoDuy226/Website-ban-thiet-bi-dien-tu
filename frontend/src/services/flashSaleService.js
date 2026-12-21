import { apiClient } from '../api/client'
import { timeRangesOverlap, validateFlashSaleCampaign, validateFlashSaleItem } from '../utils/flashSale'

const DEMO_STORAGE_KEY = 'mach_flash_sales_demo_v1'

function isEndpointUnavailable(error) {
  const status = error?.response?.status
  return !error?.response || status === 404 || status === 501
}

function isCanceled(error) {
  return error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED'
}

function toSafeNumber(value, fallback = 0) {
  const numeric = Number(value)
  return Number.isFinite(numeric) ? numeric : fallback
}

function normalizeItem(raw, fallbackCampaignId = null) {
  const quantity = Math.max(0, Math.round(toSafeNumber(raw.quantity ?? raw.stockLimit, 0)))
  const soldCount = Math.max(0, Math.round(toSafeNumber(raw.soldCount, 0)))
  const remainingQuantity =
    raw.remainingQuantity !== undefined && raw.remainingQuantity !== null
      ? Math.max(0, Math.round(toSafeNumber(raw.remainingQuantity, 0)))
      : Math.max(0, quantity - soldCount)
  const originalPrice = toSafeNumber(raw.originalPrice ?? raw.basePrice ?? raw.price, 0)
  const salePrice = toSafeNumber(raw.salePrice ?? raw.flashSalePrice, 0)
  const productVariantId = Number(raw.productVariantId ?? raw.variantId)

  return {
    id: raw.id ?? `${fallbackCampaignId ?? 'fs'}-${productVariantId}`,
    flashSaleId: raw.flashSaleId ?? fallbackCampaignId,
    productVariantId,
    productId: raw.productId ?? null,
    productName: raw.productName ?? raw.name ?? `Sản phẩm #${raw.productId ?? productVariantId}`,
    productSlug: raw.productSlug ?? raw.slug ?? '',
    variantName: raw.variantName ?? raw.variantLabel ?? '',
    sku: raw.sku ?? '',
    thumbnailUrl: raw.thumbnailUrl ?? raw.imageUrl ?? null,
    originalPrice,
    salePrice,
    quantity,
    soldCount,
    remainingQuantity,
    stockQuantity: raw.stockQuantity ?? null,
  }
}

function normalizeCampaign(raw) {
  const items = Array.isArray(raw.items)
    ? raw.items.map((item) => normalizeItem(item, raw.id))
    : []
  return {
    id: raw.id,
    name: raw.name ?? 'Flash Sale',
    startsAt: raw.startsAt,
    endsAt: raw.endsAt,
    isActive: raw.isActive !== false,
    items,
  }
}

/**
 * Chuẩn hóa phản hồi từ GET /api/flash-sales/active (hỗ trợ cả dạng danh sách đợt, một đợt hoặc danh sách item phẳng).
 */
export function normalizeActiveFlashSales(payload) {
  if (!payload) return []
  const list = Array.isArray(payload) ? payload : Array.isArray(payload.items) && !payload.endsAt ? payload.items : [payload]
  if (list.length === 0) return []

  const looksLikeCampaigns = list.some((entry) => Array.isArray(entry?.items))
  if (looksLikeCampaigns) {
    return list.map(normalizeCampaign).filter((campaign) => campaign.isActive && campaign.items.length > 0)
  }

  // Trường hợp API trả mảng FlashSaleItem phẳng
  const byCampaign = new Map()
  for (const entry of list) {
    const campaignId = entry.flashSaleId ?? 'active'
    if (!byCampaign.has(campaignId)) {
      byCampaign.set(campaignId, {
        id: campaignId,
        name: entry.flashSaleName ?? entry.name ?? 'Flash Sale đang diễn ra',
        startsAt: entry.startsAt ?? new Date(Date.now() - 3600 * 1000).toISOString(),
        endsAt: entry.endsAt ?? new Date(Date.now() + 6 * 3600 * 1000).toISOString(),
        isActive: true,
        items: [],
      })
    }
    byCampaign.get(campaignId).items.push(normalizeItem(entry, campaignId))
  }
  return [...byCampaign.values()]
}

function normalizeAdminCampaignList(payload) {
  if (Array.isArray(payload)) return payload.map(normalizeCampaign)
  if (Array.isArray(payload?.items)) return payload.items.map(normalizeCampaign)
  return []
}

function readDemoStore() {
  try {
    const raw = localStorage.getItem(DEMO_STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw)
    return Array.isArray(parsed) ? parsed.map(normalizeCampaign) : null
  } catch {
    return null
  }
}

function writeDemoStore(campaigns) {
  try {
    localStorage.setItem(DEMO_STORAGE_KEY, JSON.stringify(campaigns))
  } catch {
    // Bỏ qua lỗi quota trình duyệt trong chế độ dữ liệu mẫu
  }
}

function pickDemoItems(products) {
  const items = []
  for (const product of products || []) {
    const variant =
      product.variants?.find((v) => v.stockQuantity > 0 && v.price > 0) ??
      product.variants?.find((v) => v.price > 0)
    if (!variant) continue
    const discountRate = items.length % 2 === 0 ? 0.14 : 0.18
    const salePrice = Math.max(1000, Math.round((variant.price * (1 - discountRate)) / 10000) * 10000)
    if (salePrice >= variant.price) continue
    const quantity = Math.min(Math.max(variant.stockQuantity || 10, 5), 20)
    const soldCount = Math.max(1, Math.floor(quantity * (items.length % 3 === 0 ? 0.65 : 0.35)))
    items.push({
      id: 1000 + items.length + 1,
      flashSaleId: 1,
      productVariantId: variant.id,
      productId: product.id,
      productName: product.name,
      productSlug: product.slug,
      variantName: variant.name,
      sku: variant.sku,
      thumbnailUrl: variant.imageUrl || product.thumbnailUrl,
      originalPrice: variant.price,
      salePrice,
      quantity,
      soldCount,
      remainingQuantity: Math.max(0, quantity - soldCount),
      stockQuantity: variant.stockQuantity,
    })
    if (items.length >= 4) break
  }
  return items
}

function buildSeedDemoCampaigns(products = []) {
  const now = Date.now()
  const hour = 3600 * 1000
  const activeItems = pickDemoItems(products)
  const upcomingCandidate = (products || [])
    .slice(4)
    .flatMap((product) =>
      (product.variants || [])
        .filter((v) => v.price > 0 && !activeItems.some((item) => item.productVariantId === v.id))
        .slice(0, 1)
        .map((variant) => ({ product, variant })),
    )[0]

  const upcomingItems = upcomingCandidate
    ? [
        {
          id: 2001,
          flashSaleId: 2,
          productVariantId: upcomingCandidate.variant.id,
          productId: upcomingCandidate.product.id,
          productName: upcomingCandidate.product.name,
          productSlug: upcomingCandidate.product.slug,
          variantName: upcomingCandidate.variant.name,
          sku: upcomingCandidate.variant.sku,
          thumbnailUrl: upcomingCandidate.variant.imageUrl || upcomingCandidate.product.thumbnailUrl,
          originalPrice: upcomingCandidate.variant.price,
          salePrice: Math.max(1000, Math.round((upcomingCandidate.variant.price * 0.88) / 10000) * 10000),
          quantity: 12,
          soldCount: 0,
          remainingQuantity: 12,
          stockQuantity: upcomingCandidate.variant.stockQuantity,
        },
      ]
    : []

  return [
    {
      id: 1,
      name: 'Flash Sale Cuối Tuần',
      startsAt: new Date(now - 2 * hour).toISOString(),
      endsAt: new Date(now + 10 * hour).toISOString(),
      isActive: true,
      items: activeItems,
    },
    {
      id: 2,
      name: 'Săn Deal Công Nghệ Đợt Tới',
      startsAt: new Date(now + 24 * hour).toISOString(),
      endsAt: new Date(now + 48 * hour).toISOString(),
      isActive: true,
      items: upcomingItems,
    },
  ]
}

async function ensureDemoCampaigns(products) {
  const existing = readDemoStore()
  if (existing) return existing
  let catalogProducts = products
  if (!catalogProducts) {
    try {
      catalogProducts = await fetchCatalogProductsForPicker()
    } catch {
      catalogProducts = []
    }
  }
  const seeded = buildSeedDemoCampaigns(catalogProducts)
  writeDemoStore(seeded)
  return seeded
}

export async function resetDemoFlashSales(products) {
  const seeded = buildSeedDemoCampaigns(products)
  writeDemoStore(seeded)
  return seeded
}

/**
 * Tải danh sách sản phẩm kèm biến thể để phục vụ dropdown chọn biến thể Flash Sale.
 */
export async function fetchCatalogProductsForPicker(signal) {
  const first = await apiClient.get('/products', { params: { page: 1, pageSize: 100 }, signal })
  const items = [...(first.data?.items ?? [])]
  const totalPages = Math.min(Number(first.data?.totalPages ?? 1), 5)

  for (let page = 2; page <= totalPages; page += 1) {
    if (signal?.aborted) break
    const next = await apiClient.get('/products', { params: { page, pageSize: 100 }, signal })
    items.push(...(next.data?.items ?? []))
  }
  return items
}

/**
 * Tải danh sách Flash Sale đang diễn ra cho trang chủ.
 * Chỉ fallback dữ liệu mẫu khi BE chưa có endpoint (404/501) hoặc mất kết nối.
 */
export async function fetchActiveFlashSales(signal) {
  try {
    const { data } = await apiClient.get('/flash-sales/active', { signal })
    return { source: 'api', campaigns: normalizeActiveFlashSales(data) }
  } catch (error) {
    if (isCanceled(error)) throw error
    if (!isEndpointUnavailable(error)) throw error

    const demo = await ensureDemoCampaigns()
    if (signal?.aborted) throw new DOMException('Aborted', 'AbortError')
    const now = Date.now()
    const active = demo.filter((campaign) => {
      const startMs = new Date(campaign.startsAt).getTime()
      const endMs = new Date(campaign.endsAt).getTime()
      return campaign.isActive && startMs <= now && endMs > now && campaign.items.length > 0
    })
    return { source: 'demo', campaigns: active }
  }
}

/**
 * Tải toàn bộ đợt Flash Sale cho trang quản trị Admin / Marketing.
 */
export async function fetchAdminFlashSales(signal, products) {
  try {
    const { data } = await apiClient.get('/admin/flash-sales', { signal })
    return { source: 'api', campaigns: normalizeAdminCampaignList(data) }
  } catch (error) {
    if (isCanceled(error)) throw error
    if (!isEndpointUnavailable(error)) throw error
    const campaigns = await ensureDemoCampaigns(products)
    return { source: 'demo', campaigns }
  }
}

function makeDemoError(message, status = 400) {
  const err = new Error(message)
  err.response = { status, data: { detail: message } }
  return err
}

export async function createFlashSaleCampaign(payload, source) {
  if (source === 'demo') {
    const validation = validateFlashSaleCampaign(payload)
    if (validation) throw makeDemoError(validation)
    const campaigns = readDemoStore() ?? []
    const nextId = campaigns.reduce((max, item) => Math.max(max, Number(item.id) || 0), 0) + 1
    const created = normalizeCampaign({ id: nextId, ...payload, items: [] })
    writeDemoStore([created, ...campaigns])
    return created
  }
  const { data } = await apiClient.post('/admin/flash-sales', payload)
  return normalizeCampaign(data)
}

export async function updateFlashSaleCampaign(id, payload, source) {
  if (source === 'demo') {
    const validation = validateFlashSaleCampaign(payload)
    if (validation) throw makeDemoError(validation)
    const campaigns = readDemoStore() ?? []
    const existing = campaigns.find((campaign) => campaign.id === id)
    if (payload.isActive && existing?.items?.length) {
      const variantIds = new Set(existing.items.map((item) => item.productVariantId))
      const overlap = campaigns.find(
        (other) =>
          other.id !== id &&
          other.isActive &&
          timeRangesOverlap(payload.startsAt, payload.endsAt, other.startsAt, other.endsAt) &&
          (other.items || []).some((item) => variantIds.has(item.productVariantId)),
      )
      if (overlap) {
        throw makeDemoError(`Khoảng thời gian này chồng với đợt “${overlap.name}” cho cùng biến thể sản phẩm.`, 409)
      }
    }
    const next = campaigns.map((campaign) =>
      campaign.id === id ? normalizeCampaign({ ...campaign, ...payload, id }) : campaign,
    )
    writeDemoStore(next)
    return next.find((campaign) => campaign.id === id)
  }
  const { data } = await apiClient.put(`/admin/flash-sales/${id}`, payload)
  return normalizeCampaign(data)
}

export async function deleteFlashSaleCampaign(id, source) {
  if (source === 'demo') {
    const campaigns = readDemoStore() ?? []
    writeDemoStore(campaigns.filter((campaign) => campaign.id !== id))
    return
  }
  await apiClient.delete(`/admin/flash-sales/${id}`)
}

export async function addFlashSaleItem(campaignId, payload, variantMeta, source) {
  if (source === 'demo') {
    const campaigns = readDemoStore() ?? []
    const validation = validateFlashSaleItem(payload, variantMeta?.price, campaigns, campaignId)
    if (validation) throw makeDemoError(validation, validation.includes('chồng thời gian') ? 409 : 400)
    const maxItemId = campaigns
      .flatMap((c) => c.items)
      .reduce((max, item) => Math.max(max, Number(item.id) || 0), 1000)
    const created = normalizeItem(
      {
        id: maxItemId + 1,
        flashSaleId: campaignId,
        productVariantId: Number(payload.productVariantId),
        productId: variantMeta?.productId ?? null,
        productName: variantMeta?.productName ?? '',
        productSlug: variantMeta?.productSlug ?? '',
        variantName: variantMeta?.variantName ?? '',
        sku: variantMeta?.sku ?? '',
        thumbnailUrl: variantMeta?.thumbnailUrl ?? null,
        originalPrice: variantMeta?.price ?? 0,
        salePrice: Number(payload.salePrice),
        quantity: Number(payload.quantity),
        soldCount: 0,
        stockQuantity: variantMeta?.stockQuantity ?? null,
      },
      campaignId,
    )
    const next = campaigns.map((campaign) =>
      campaign.id === campaignId ? { ...campaign, items: [...campaign.items, created] } : campaign,
    )
    writeDemoStore(next)
    return created
  }
  const { data } = await apiClient.post(`/admin/flash-sales/${campaignId}/items`, {
    productVariantId: Number(payload.productVariantId),
    salePrice: Number(payload.salePrice),
    quantity: Number(payload.quantity),
  })
  return normalizeItem(data, campaignId)
}

export async function updateFlashSaleItem(campaignId, itemId, payload, basePrice, source) {
  if (source === 'demo') {
    const campaigns = readDemoStore() ?? []
    const validation = validateFlashSaleItem(
      { productVariantId: payload.productVariantId, salePrice: payload.salePrice, quantity: payload.quantity },
      basePrice,
      campaigns,
      campaignId,
      itemId,
    )
    if (validation) throw makeDemoError(validation, 400)
    const next = campaigns.map((campaign) => {
      if (campaign.id !== campaignId) return campaign
      return {
        ...campaign,
        items: campaign.items.map((item) => {
          if (item.id !== itemId) return item
          const quantity = Number(payload.quantity)
          return normalizeItem({
            ...item,
            salePrice: Number(payload.salePrice),
            quantity,
            remainingQuantity: Math.max(0, quantity - item.soldCount),
          }, campaignId)
        }),
      }
    })
    writeDemoStore(next)
    return next.find((c) => c.id === campaignId)?.items.find((i) => i.id === itemId)
  }
  const { data } = await apiClient.put(`/admin/flash-sales/${campaignId}/items/${itemId}`, {
    salePrice: Number(payload.salePrice),
    quantity: Number(payload.quantity),
  })
  return normalizeItem(data, campaignId)
}

export async function deleteFlashSaleItem(campaignId, itemId, source) {
  if (source === 'demo') {
    const campaigns = readDemoStore() ?? []
    const next = campaigns.map((campaign) =>
      campaign.id === campaignId
        ? { ...campaign, items: campaign.items.filter((item) => item.id !== itemId) }
        : campaign,
    )
    writeDemoStore(next)
    return
  }
  await apiClient.delete(`/admin/flash-sales/${campaignId}/items/${itemId}`)
}
