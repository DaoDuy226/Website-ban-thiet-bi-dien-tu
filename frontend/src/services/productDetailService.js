import { apiClient } from '../api/client'
import { getVariantPricing } from '../utils/flashSale'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import {
  extractProductHighlights,
  getCanonicalSpecs,
  parseComparableBattery,
  parseMaxCapacityToGb,
  readConnectivityList,
} from '../utils/productSpecs'

const CATEGORY_GALLERY_EXTRAS = {
  'dien-thoai': [
    {
      url: 'https://images.unsplash.com/photo-1592750475338-74b7b21085ab?auto=format&fit=crop&w=1000&q=85',
      caption: 'Cụm camera & mặt lưng kính mờ',
    },
    {
      url: 'https://images.unsplash.com/photo-1610945415295-d9bbf067e59c?auto=format&fit=crop&w=1000&q=85',
      caption: 'Màn hình tràn viền độ sáng cao',
    },
    {
      url: 'https://images.unsplash.com/photo-1511707171634-5f897ff02aa9?auto=format&fit=crop&w=1000&q=85',
      caption: 'Khung viền hoàn thiện nguyên khối',
    },
  ],
  laptop: [
    {
      url: 'https://images.unsplash.com/photo-1517336714731-489689fd1ca8?auto=format&fit=crop&w=1000&q=85',
      caption: 'Góc mở bản lề & bàn phím chiclet',
    },
    {
      url: 'https://images.unsplash.com/photo-1541807084-5c52b6b3adef?auto=format&fit=crop&w=1000&q=85',
      caption: 'Màn hình sắc nét chuẩn đồ họa',
    },
    {
      url: 'https://images.unsplash.com/photo-1496181133206-80ce9b88a853?auto=format&fit=crop&w=1000&q=85',
      caption: 'Thiết kế mỏng nhẹ dễ di chuyển',
    },
  ],
  'may-tinh-bang': [
    {
      url: 'https://images.unsplash.com/photo-1544244015-0df4b3ffc6b0?auto=format&fit=crop&w=1000&q=85',
      caption: 'Trải nghiệm hiển thị toàn màn hình',
    },
    {
      url: 'https://images.unsplash.com/photo-1585790050230-5dd28404ccb9?auto=format&fit=crop&w=1000&q=85',
      caption: 'Hỗ trợ bút cảm ứng & ghi chú nhanh',
    },
    {
      url: 'https://images.unsplash.com/photo-1561154464-82e9adf32764?auto=format&fit=crop&w=1000&q=85',
      caption: 'Viền mỏng tối ưu làm việc đa nhiệm',
    },
  ],
  'dong-ho-thong-minh': [
    {
      url: 'https://images.unsplash.com/photo-1546868871-7041f2a55e12?auto=format&fit=crop&w=1000&q=85',
      caption: 'Mặt đồng hồ hiển thị ngoài trời rõ nét',
    },
    {
      url: 'https://images.unsplash.com/photo-1579586337278-3befd40fd17a?auto=format&fit=crop&w=1000&q=85',
      caption: 'Cảm biến theo dõi sức khỏe thế hệ mới',
    },
  ],
  'phu-kien': [
    {
      url: 'https://images.unsplash.com/photo-1600294037681-c80b4cb5b434?auto=format&fit=crop&w=1000&q=85',
      caption: 'Hộp sạc nhỏ gọn chuẩn USB-C',
    },
    {
      url: 'https://images.unsplash.com/photo-1505740420928-5e560c06d30e?auto=format&fit=crop&w=1000&q=85',
      caption: 'Chất âm cân bằng, chống ồn chủ động',
    },
  ],
}

export const SPEC_TOOLTIPS = {
  screen: 'Kích thước đường chéo và công nghệ tấm nền quyết định độ tương phản, màu sắc và độ sáng ngoài trời.',
  refreshRate: 'Tần số quét càng cao (120Hz–240Hz) thì thao tác vuốt cuộn, chuyển cảnh và chơi game càng mượt.',
  chip: 'Bộ xử lý trung tâm quyết định tốc độ mở ứng dụng, xử lý đồ họa, AI và hiệu suất năng lượng.',
  ram: 'Dung lượng bộ nhớ tạm càng lớn giúp đa nhiệm nhiều ứng dụng cùng lúc không bị tải lại.',
  storage: 'Không gian lưu trữ hệ điều hành, ứng dụng, ảnh/video chất lượng cao và tài liệu cá nhân.',
  battery: 'Dung lượng pin (mAh/Wh) kết hợp công suất sạc nhanh giúp kéo dài thời gian sử dụng liên tục.',
  connectivity: 'Các chuẩn kết nối không dây và có dây tốc độ cao hỗ trợ truyền dữ liệu và sạc nhanh.',
}

export const COMPARE_PRESETS = [
  {
    id: 'flagship-phones',
    title: 'So sánh 3 Điện thoại nổi bật',
    subtitle: 'Apple iPhone · Samsung Galaxy · Xiaomi Redmi',
    category: 'dien-thoai',
  },
  {
    id: 'laptop-lineup',
    title: 'So sánh 3 Laptop nổi bật',
    subtitle: 'ASUS Vivobook · ASUS TUF Gaming · Dell Inspiron',
    category: 'laptop',
  },
]

function isCanceledError(error) {
  return error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED' || error?.name === 'AbortError'
}

export function buildProductGallery(product) {
  const apiImages = Array.isArray(product.images)
    ? [...product.images]
        .filter((img) => img?.url)
        .sort((a, b) => (a.sortOrder ?? 0) - (b.sortOrder ?? 0))
    : []

  const seen = new Set()
  const gallery = []

  if (apiImages.length > 0) {
    if (product.thumbnailUrl && !apiImages.some((img) => img.url === product.thumbnailUrl)) {
      seen.add(product.thumbnailUrl)
      gallery.push({
        id: `${product.id}-thumb`,
        url: product.thumbnailUrl,
        caption: `${product.name} — Ảnh chính thức`,
        sortOrder: -1,
      })
    }

    apiImages.forEach((img, index) => {
      if (seen.has(img.url)) return
      seen.add(img.url)
      gallery.push({
        id: img.id ?? `${product.id}-img-${index + 1}`,
        url: img.url,
        caption: img.caption || `${product.name} — Góc nhìn ${index + 1}`,
        sortOrder: img.sortOrder ?? index,
      })
    })

    for (const variant of product.variants || []) {
      if (variant.imageUrl && !seen.has(variant.imageUrl)) {
        seen.add(variant.imageUrl)
        gallery.push({
          id: `${product.id}-variant-${variant.id}`,
          url: variant.imageUrl,
          caption: variant.name ? `${product.name} (${variant.name})` : product.name,
          sortOrder: gallery.length,
        })
      }
    }
    return gallery
  }

  if (product.thumbnailUrl) {
    seen.add(product.thumbnailUrl)
    gallery.push({
      id: `${product.id}-main`,
      url: product.thumbnailUrl,
      caption: `${product.name} — Ảnh chính thức`,
      sortOrder: 0,
    })
  }

  for (const variant of product.variants || []) {
    if (variant.imageUrl && !seen.has(variant.imageUrl)) {
      seen.add(variant.imageUrl)
      gallery.push({
        id: `${product.id}-variant-${variant.id}`,
        url: variant.imageUrl,
        caption: variant.name ? `${product.name} (${variant.name})` : product.name,
        sortOrder: gallery.length,
      })
    }
  }

  const extras = CATEGORY_GALLERY_EXTRAS[product.categorySlug] || []
  extras.forEach((item, index) => {
    if (!seen.has(item.url)) {
      seen.add(item.url)
      gallery.push({
        id: `${product.id}-extra-${index + 1}`,
        url: item.url,
        caption: item.caption,
        sortOrder: gallery.length,
      })
    }
  })

  return gallery
}

function buildSpecGroups(product) {
  const variants = product.variants || []
  const storagesText = [...new Set(variants.map((v) => v.storage).filter(Boolean))].join(' / ')
  const colorsText = [...new Set(variants.map((v) => v.color).filter(Boolean))].join(', ')
  const { canonical, extras } = getCanonicalSpecs(product.specifications)
  const connectivityList = readConnectivityList(canonical.connectivity)
  const groups = []

  const displayRows = [
    canonical.screen
      ? { key: 'screen', label: 'Màn hình', value: canonical.screen, tooltip: SPEC_TOOLTIPS.screen }
      : null,
    canonical.refreshRate
      ? {
          key: 'refreshRate',
          label: 'Tần số quét',
          value: canonical.refreshRate,
          tooltip: SPEC_TOOLTIPS.refreshRate,
        }
      : null,
  ].filter(Boolean)

  if (displayRows.length > 0) {
    groups.push({ title: 'Màn hình & Hiển thị', rows: displayRows })
  }

  const storageValue = storagesText || canonical.storage
  const performanceRows = [
    canonical.chip
      ? { key: 'chip', label: 'Vi xử lý (Chip)', value: canonical.chip, tooltip: SPEC_TOOLTIPS.chip }
      : null,
    canonical.ram
      ? { key: 'ram', label: 'RAM', value: canonical.ram, tooltip: SPEC_TOOLTIPS.ram }
      : null,
    storageValue
      ? { key: 'storage', label: 'Tùy chọn lưu trữ', value: storageValue, tooltip: SPEC_TOOLTIPS.storage }
      : null,
  ].filter(Boolean)

  if (performanceRows.length > 0) {
    groups.push({ title: 'Hiệu năng & Bộ nhớ', rows: performanceRows })
  }

  const batteryAndConnectRows = [
    canonical.battery
      ? {
          key: 'battery',
          label: 'Pin & Công nghệ sạc',
          value: canonical.battery,
          tooltip: SPEC_TOOLTIPS.battery,
        }
      : null,
    connectivityList.length > 0
      ? {
          key: 'connectivity',
          label: 'Kết nối hỗ trợ',
          value: connectivityList.join(' · '),
          tooltip: SPEC_TOOLTIPS.connectivity,
        }
      : null,
    colorsText
      ? { key: 'colors', label: 'Màu sắc chính hãng', value: colorsText, tooltip: null }
      : null,
    {
      key: 'warranty',
      label: 'Bảo hành',
      value: 'Chính hãng 12 tháng · 1 đổi 1 trong 30 ngày',
      tooltip: null,
    },
  ].filter(Boolean)

  groups.push({ title: 'Pin, Kết nối & Phiên bản', rows: batteryAndConnectRows })

  const extraRows = extras.map((item) => ({
    key: item.key,
    label: item.label,
    value: item.value,
    tooltip: null,
  }))

  if (extraRows.length > 0) {
    groups.push({ title: 'Thông số bổ sung', rows: extraRows })
  }

  return groups
}

function parseNumeric(raw) {
  if (!raw) return 0
  const match = String(raw).replace(/\./g, '').match(/\d+(?:,\d+)?/)
  return match ? Number(match[0].replace(',', '.')) : 0
}

function findWinnerProductIds(products, values, mode = 'max') {
  if (products.length < 2) return []
  const valid = values.filter((val) => Number.isFinite(val) && val > 0)
  if (valid.length < 2) return []
  const allEqual = valid.every((val) => val === valid[0])
  if (allEqual) return []

  const target = mode === 'min' ? Math.min(...valid) : Math.max(...valid)
  return products
    .filter((_, index) => values[index] === target)
    .map((product) => product.id)
}

export function getComparisonMatrix(products) {
  if (!products.length) return []

  const baseVariants = products.map((product) => {
    const variants = product.variants || []
    return variants.find((v) => v.stockQuantity > 0) || variants[0] || null
  })
  const basePricings = baseVariants.map((variant, idx) => {
    const pricing = getVariantPricing(variant)
    const fallbackPrice = products[idx]?.minPrice ?? 0
    return {
      effectivePrice: variant ? pricing.effectivePrice : fallbackPrice,
      isFlashSale: pricing.isFlashSale,
    }
  })

  const parsedSpecs = products.map((product) => getCanonicalSpecs(product.specifications))
  const batteryMeasures = parsedSpecs.map((item) => parseComparableBattery(item.canonical.battery))
  const sameBatteryUnit =
    batteryMeasures.length >= 2 &&
    batteryMeasures.every((m) => m && m.unit === batteryMeasures[0].unit)

  const extraColumns = new Map()
  for (const parsed of parsedSpecs) {
    for (const extra of parsed.extras) {
      if (!extraColumns.has(extra.label)) {
        extraColumns.set(extra.label, extra.key)
      }
    }
  }

  const rawGroups = [
    {
      title: 'Giá bán & Đánh giá',
      rows: [
        {
          key: 'price',
          label: 'Giá tốt nhất',
          tooltip: null,
          cells: basePricings.map((item) =>
            item.effectivePrice > 0
              ? `${formatVnd(item.effectivePrice)}${item.isFlashSale ? ' (Flash Sale)' : ''}`
              : 'Liên hệ',
          ),
          bestProductIds: findWinnerProductIds(
            products,
            basePricings.map((item) => item.effectivePrice),
            'min',
          ),
        },
        {
          key: 'rating',
          label: 'Đánh giá người dùng',
          tooltip: null,
          cells: products.map((product) => `${product.rating ?? 0}/5 (${product.reviewCount ?? 0} lượt)`),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product) => product.rating ?? 0),
            'max',
          ),
        },
      ],
    },
    {
      title: 'Màn hình & Hiển thị',
      rows: [
        {
          key: 'screen',
          label: 'Tấm nền & Kích thước',
          tooltip: SPEC_TOOLTIPS.screen,
          cells: parsedSpecs.map((item) => item.canonical.screen || '—'),
          bestProductIds: [],
        },
        {
          key: 'refreshRate',
          label: 'Tần số quét màn hình',
          tooltip: SPEC_TOOLTIPS.refreshRate,
          cells: parsedSpecs.map((item) => item.canonical.refreshRate || '—'),
          bestProductIds: findWinnerProductIds(
            products,
            parsedSpecs.map((item) => parseNumeric(item.canonical.refreshRate)),
            'max',
          ),
        },
      ],
    },
    {
      title: 'Hiệu năng & Bộ nhớ',
      rows: [
        {
          key: 'chip',
          label: 'Vi xử lý (Chipset)',
          tooltip: SPEC_TOOLTIPS.chip,
          cells: parsedSpecs.map((item) => item.canonical.chip || '—'),
          bestProductIds: [],
        },
        {
          key: 'ram',
          label: 'Dung lượng RAM',
          tooltip: SPEC_TOOLTIPS.ram,
          cells: parsedSpecs.map((item) => item.canonical.ram || '—'),
          bestProductIds: findWinnerProductIds(
            products,
            parsedSpecs.map((item) => parseMaxCapacityToGb(item.canonical.ram)),
            'max',
          ),
        },
        {
          key: 'storage',
          label: 'Bộ nhớ tối đa',
          tooltip: SPEC_TOOLTIPS.storage,
          cells: products.map((product, idx) => {
            const storages = [
              ...new Set((product.variants || []).map((variant) => variant.storage).filter(Boolean)),
            ]
            return storages.length > 0 ? storages.join(' / ') : parsedSpecs[idx].canonical.storage || '—'
          }),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product, idx) =>
              Math.max(
                parseMaxCapacityToGb(parsedSpecs[idx].canonical.storage),
                ...(product.variants || []).map((variant) => parseMaxCapacityToGb(variant.storage)),
              ),
            ),
            'max',
          ),
        },
      ],
    },
    {
      title: 'Pin & Kết nối',
      rows: [
        {
          key: 'battery',
          label: 'Pin & Sạc nhanh',
          tooltip: SPEC_TOOLTIPS.battery,
          cells: parsedSpecs.map((item) => item.canonical.battery || '—'),
          bestProductIds: sameBatteryUnit
            ? findWinnerProductIds(
                products,
                batteryMeasures.map((m) => m.value),
                'max',
              )
            : [],
        },
        {
          key: 'connectivity',
          label: 'Kết nối hỗ trợ',
          tooltip: SPEC_TOOLTIPS.connectivity,
          cells: parsedSpecs.map(
            (item) => readConnectivityList(item.canonical.connectivity).join(' · ') || '—',
          ),
          bestProductIds: findWinnerProductIds(
            products,
            parsedSpecs.map((item) => readConnectivityList(item.canonical.connectivity).length),
            'max',
          ),
        },
      ],
    },
  ]

  if (extraColumns.size > 0) {
    rawGroups.push({
      title: 'Thông số bổ sung',
      rows: [...extraColumns.entries()].map(([label, key]) => ({
        key,
        label,
        tooltip: null,
        cells: parsedSpecs.map((parsed) => {
          const found = parsed.extras.find((extra) => extra.label === label)
          return found ? found.value : '—'
        }),
        bestProductIds: [],
      })),
    })
  }

  return rawGroups
    .map((group) => ({
      ...group,
      rows: group.rows
        .filter((row) => row.cells.some((cell) => String(cell).trim() !== '—'))
        .map((row) => {
          const normalized = new Set(row.cells.map((cell) => String(cell).trim()))
          return {
            ...row,
            isDifferent: normalized.size > 1,
          }
        }),
    }))
    .filter((group) => group.rows.length > 0)
}

export async function fetchProductDetailFromApi(slug, signal) {
  const { data } = await apiClient.get(`/products/${encodeURIComponent(slug)}`, { signal })
  return data
}

export async function fetchProductByIdFromApi(id, signal) {
  const { data } = await apiClient.get(`/products/by-id/${encodeURIComponent(id)}`, { signal })
  return data
}

export async function fetchProductCompareFromApi(ids, signal) {
  const cleanIds = [...new Set(ids.map(Number).filter((id) => Number.isInteger(id) && id > 0))]
  const { data } = await apiClient.get('/products/compare', {
    params: { ids: cleanIds.join(',') },
    signal,
  })
  return data
}

function normalizeApiDetailRecord(data, relatedProducts = []) {
  const variants = Array.isArray(data.variants) ? data.variants : []
  const gallery = buildProductGallery(data)
  const specGroups = buildSpecGroups(data)
  const fallbackDesc = `${data.shortDescription || data.name} — phân phối chính hãng tại Shop Điện Tử Se347.R13, đầy đủ hóa đơn VAT và bảo hành chính hãng.`

  return {
    ...data,
    variants,
    gallery,
    specGroups,
    highlights: Array.isArray(data.highlights) && data.highlights.length > 0
      ? data.highlights
      : extractProductHighlights(data),
    fullDescription: data.description?.trim() || fallbackDesc,
    relatedProducts,
  }
}

export async function fetchProductDetailWithRelated(slug, signal) {
  try {
    const data = await fetchProductDetailFromApi(slug, signal)
    let relatedProducts = []
    try {
      const { data: relatedData } = await apiClient.get('/products', {
        params: { category: data.categorySlug, page: 1, pageSize: 5 },
        signal,
      })
      relatedProducts = (relatedData?.items || [])
        .filter((item) => item.id !== data.id)
        .slice(0, 4)
    } catch (relatedErr) {
      if (isCanceledError(relatedErr)) throw relatedErr
    }

    return {
      source: 'api',
      product: normalizeApiDetailRecord(data, relatedProducts),
    }
  } catch (error) {
    if (isCanceledError(error)) throw error
    if (error.response?.status === 404) {
      return { source: 'api', product: null }
    }
    throw error
  }
}

function toWishlistCardModel(product, entry) {
  const variants = Array.isArray(product.variants) ? product.variants : []
  const defaultVariant =
    product.defaultVariant ||
    variants.find((variant) => variant.stockQuantity > 0) ||
    variants[0] ||
    null
  const pricing = getVariantPricing(defaultVariant)
  const effectivePrice = defaultVariant ? pricing.effectivePrice : product.minPrice ?? 0
  const comparePrice = defaultVariant ? pricing.comparePrice : null
  const promoDiscount =
    comparePrice && comparePrice > effectivePrice ? comparePrice - effectivePrice : 0

  return {
    ...product,
    variants,
    defaultVariant,
    minPrice: effectivePrice,
    comparePrice,
    isFlashSale: pricing.isFlashSale,
    discountPercent: pricing.discountPercent,
    savedAt: entry.savedAt || null,
    savedPrice: entry.savedPrice || effectivePrice,
    priceDropFromSaved: 0,
    promoDiscount,
    hasStock: Boolean(product.inStock ?? variants.some((variant) => variant.stockQuantity > 0)),
  }
}

function toUnavailableWishlistModel(entry, reason) {
  return {
    id: entry.id,
    name: entry.name || `Sản phẩm #${entry.id}`,
    slug: entry.slug || '',
    brandName: reason === 'not-found' ? 'Không còn tồn tại' : 'Tạm lỗi kết nối',
    categoryName: '',
    thumbnailUrl: entry.thumbnailUrl || null,
    variants: [],
    defaultVariant: null,
    minPrice: entry.savedPrice || 0,
    savedAt: entry.savedAt || null,
    savedPrice: entry.savedPrice || 0,
    priceDropFromSaved: 0,
    promoDiscount: 0,
    hasStock: false,
    loadFailed: true,
    unavailableReason: reason,
  }
}

export async function fetchWishlistProducts(storedItems, signal, productCache = new Map()) {
  if (!Array.isArray(storedItems) || storedItems.length === 0) {
    return { source: 'api', items: [], failedCount: 0, notFoundCount: 0 }
  }

  const results = await Promise.allSettled(
    storedItems.map((entry) => productCache.get(entry.id) ?? fetchProductByIdFromApi(entry.id, signal)),
  )

  if (signal?.aborted) {
    throw new DOMException('Aborted', 'AbortError')
  }

  let failedCount = 0
  let notFoundCount = 0
  const items = storedItems.map((entry, idx) => {
    const res = results[idx]
    if (res.status === 'fulfilled' && res.value) {
      productCache.set(entry.id, res.value)
      return toWishlistCardModel(res.value, entry)
    }
    const status = res.status === 'rejected' ? res.reason?.response?.status : 0
    if (status === 404) {
      notFoundCount += 1
      return toUnavailableWishlistModel(entry, 'not-found')
    }
    failedCount += 1
    return toUnavailableWishlistModel(entry, 'network')
  })

  return { source: 'api', items, failedCount, notFoundCount }
}

export async function fetchProductCompareData(ids, signal) {
  const cleanIds = [...new Set(ids.map(Number).filter((id) => Number.isInteger(id) && id > 0))]
  if (cleanIds.length === 0) {
    return { source: 'api', products: [], sameCategory: true, rows: [], missingIds: [] }
  }

  if (cleanIds.length === 1) {
    try {
      const item = await fetchProductByIdFromApi(cleanIds[0], signal)
      return {
        source: 'api',
        products: item ? [item] : [],
        sameCategory: true,
        rows: [],
        missingIds: item ? [] : [cleanIds[0]],
      }
    } catch (error) {
      if (isCanceledError(error)) throw error
      if (error.response?.status === 404) {
        return { source: 'api', products: [], sameCategory: true, rows: [], missingIds: [cleanIds[0]] }
      }
      throw error
    }
  }

  try {
    const compare = await fetchProductCompareFromApi(cleanIds, signal)
    return {
      source: 'api',
      products: compare?.products || [],
      sameCategory: compare?.sameCategory ?? true,
      rows: compare?.rows || [],
      missingIds: [],
    }
  } catch (error) {
    if (isCanceledError(error)) throw error
    if (error.response?.status === 404) {
      // Nếu có ID cũ không còn tồn tại trên DB, thử nạp từng sản phẩm còn hợp lệ
      const settled = await Promise.allSettled(
        cleanIds.map((id) => fetchProductByIdFromApi(id, signal)),
      )
      if (signal?.aborted) {
        throw new DOMException('Aborted', 'AbortError')
      }
      const validProducts = []
      const missingIds = []
      const nonNotFoundErrors = []

      settled.forEach((result, idx) => {
        if (result.status === 'fulfilled' && result.value) {
          validProducts.push(result.value)
        } else if (result.status === 'rejected' && result.reason?.response?.status === 404) {
          missingIds.push(cleanIds[idx])
        } else if (result.status === 'rejected') {
          nonNotFoundErrors.push(result.reason)
        }
      })

      if (validProducts.length === 0 && nonNotFoundErrors.length > 0) {
        throw nonNotFoundErrors[0]
      }

      const categorySlugs = new Set(validProducts.map((p) => p.categorySlug).filter(Boolean))
      return {
        source: 'api',
        products: validProducts,
        sameCategory: categorySlugs.size <= 1,
        rows: [],
        missingIds,
      }
    }
    throw error
  }
}

export async function fetchComparePresetProducts(preset, signal) {
  const category = preset.category || (preset.id === 'laptop-lineup' ? 'laptop' : 'dien-thoai')
  try {
    const { data } = await apiClient.get('/products', {
      params: { category, sort: 'featured', page: 1, pageSize: 3 },
      signal,
    })
    const apiItems = Array.isArray(data?.items) ? data.items : []
    if (apiItems.length >= 2) {
      return apiItems
    }

    // Nếu danh mục trên API có dưới 2 sản phẩm, lấy bổ sung từ các sản phẩm thật trên API (không fallback ID mock)
    const { data: allData } = await apiClient.get('/products', {
      params: { sort: 'featured', page: 1, pageSize: 3 },
      signal,
    })
    const combined = [...apiItems]
    const seen = new Set(combined.map((item) => item.id))
    for (const item of allData?.items || []) {
      if (!seen.has(item.id)) {
        seen.add(item.id)
        combined.push(item)
      }
      if (combined.length >= 3) break
    }
    return combined.length >= 2 ? combined : []
  } catch (error) {
    if (isCanceledError(error)) throw error
    throw error
  }
}

export async function fetchSearchSuggestions(query, limit = 5, signal) {
  const cleanQuery = String(query || '').trim()
  if (!cleanQuery) {
    return { totalMatches: 0, items: [], source: 'api' }
  }

  try {
    const { data } = await apiClient.get('/products', {
      params: { q: cleanQuery, page: 1, pageSize: limit },
      signal,
    })
    const rawItems = Array.isArray(data?.items) ? data.items : []
    return {
      source: 'api',
      totalMatches: Number(data?.totalCount ?? rawItems.length),
      items: rawItems.map((item) => {
        const defaultVariant =
          item.defaultVariant ||
          item.variants?.find((variant) => variant.stockQuantity > 0) ||
          item.variants?.[0] ||
          null
        return {
          ...item,
          defaultVariant,
          discountPercent:
            item.maxDiscountPercent ??
            calcDiscountPercent(defaultVariant?.price, defaultVariant?.originalPrice),
        }
      }),
    }
  } catch (error) {
    if (isCanceledError(error)) throw error
    throw error
  }
}
