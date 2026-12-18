import { apiClient } from '../api/client'
import { CATALOG_PRODUCTS } from '../data/catalogData'
import { calcDiscountPercent, formatVnd, normalizeVietnamese } from '../utils/formatters'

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
    title: 'So sánh 3 Flagship Điện thoại 2026',
    subtitle: 'iPhone 16 Pro Max · Galaxy S25 Ultra · Xiaomi 15 Ultra',
    productIds: [1, 3, 5],
  },
  {
    id: 'laptop-lineup',
    title: 'So sánh Laptop Mỏng nhẹ & Hiệu năng cao',
    subtitle: 'MacBook Air M3 · MacBook Pro M4 · ASUS ROG Zephyrus G16',
    productIds: [7, 8, 9],
  },
]

function readConnectivityList(raw) {
  if (Array.isArray(raw)) return raw.map((item) => String(item).trim()).filter(Boolean)
  if (typeof raw === 'string' && raw.trim()) {
    return raw
      .split(/[·,]/)
      .map((item) => item.trim())
      .filter(Boolean)
  }
  return []
}

function isCanceledError(error) {
  return error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED'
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

const KNOWN_SPEC_KEYS = new Set([
  'screen',
  'refreshRate',
  'chip',
  'ram',
  'storage',
  'battery',
  'connectivity',
])

const EXTRA_SPEC_LABELS = {
  camera: 'Camera',
  os: 'Hệ điều hành',
  weight: 'Trọng lượng',
  gpu: 'Đồ họa (GPU)',
  ports: 'Cổng kết nối',
  audio: 'Âm thanh',
  waterResistance: 'Kháng nước / bụi',
}

function buildSpecGroups(product) {
  const specs = product.specifications || {}
  const variants = product.variants || []
  const storagesText = [...new Set(variants.map((v) => v.storage).filter(Boolean))].join(' / ')
  const colorsText = [...new Set(variants.map((v) => v.color).filter(Boolean))].join(', ')
  const connectivityList = readConnectivityList(specs.connectivity)

  const groups = [
    {
      title: 'Màn hình & Hiển thị',
      rows: [
        {
          key: 'screen',
          label: 'Màn hình',
          value: specs.screen || 'Không trang bị màn hình',
          tooltip: SPEC_TOOLTIPS.screen,
        },
        {
          key: 'refreshRate',
          label: 'Tần số quét',
          value: specs.refreshRate || 'Không áp dụng',
          tooltip: SPEC_TOOLTIPS.refreshRate,
        },
      ],
    },
    {
      title: 'Hiệu năng & Bộ nhớ',
      rows: [
        {
          key: 'chip',
          label: 'Vi xử lý (Chip)',
          value: specs.chip || 'Đang cập nhật',
          tooltip: SPEC_TOOLTIPS.chip,
        },
        {
          key: 'ram',
          label: 'RAM',
          value: specs.ram || 'Không áp dụng',
          tooltip: SPEC_TOOLTIPS.ram,
        },
        {
          key: 'storage',
          label: 'Tùy chọn lưu trữ',
          value: storagesText || specs.storage || 'Tiêu chuẩn',
          tooltip: SPEC_TOOLTIPS.storage,
        },
      ],
    },
    {
      title: 'Pin, Kết nối & Phiên bản',
      rows: [
        {
          key: 'battery',
          label: 'Pin & Công nghệ sạc',
          value: specs.battery || 'Đang cập nhật',
          tooltip: SPEC_TOOLTIPS.battery,
        },
        {
          key: 'connectivity',
          label: 'Kết nối hỗ trợ',
          value: connectivityList.length > 0 ? connectivityList.join(' · ') : 'Chuẩn tiêu chuẩn',
          tooltip: SPEC_TOOLTIPS.connectivity,
        },
        {
          key: 'colors',
          label: 'Màu sắc chính hãng',
          value: colorsText || 'Đen / Bạc',
          tooltip: null,
        },
        {
          key: 'warranty',
          label: 'Bảo hành',
          value: 'Chính hãng 12 tháng · 1 đổi 1 trong 30 ngày',
          tooltip: null,
        },
      ],
    },
  ]

  const extraRows = Object.entries(specs)
    .filter(([key, val]) => !KNOWN_SPEC_KEYS.has(key) && val !== null && val !== undefined && String(val).trim() !== '')
    .map(([key, val]) => ({
      key,
      label: EXTRA_SPEC_LABELS[key] || key,
      value: Array.isArray(val) ? val.join(' · ') : String(val),
      tooltip: null,
    }))

  if (extraRows.length > 0) {
    groups.push({ title: 'Thông số bổ sung', rows: extraRows })
  }

  return groups
}

export function getProductDetailBySlug(slug) {
  const product = CATALOG_PRODUCTS.find((item) => item.slug === slug)
  if (!product) return null

  const gallery = buildProductGallery(product)
  const specGroups = buildSpecGroups(product)
  const relatedProducts = CATALOG_PRODUCTS.filter(
    (item) =>
      item.id !== product.id &&
      (item.categorySlug === product.categorySlug || item.brandSlug === product.brandSlug),
  )
    .sort((a, b) => {
      const sameCatA = Number(a.categorySlug === product.categorySlug)
      const sameCatB = Number(b.categorySlug === product.categorySlug)
      return sameCatB - sameCatA || b.soldCount - a.soldCount
    })
    .slice(0, 4)
    .map((item) => ({
      ...item,
      defaultVariant:
        item.variants.find((variant) => variant.stockQuantity > 0) || item.variants[0],
    }))

  return {
    ...product,
    gallery,
    specGroups,
    fullDescription: `${product.shortDescription} Phiên bản phân phối chính hãng tại Shop Điện Tử Se347.R13, đầy đủ hóa đơn VAT, hỗ trợ trả góp 0% và kiểm tra toàn diện thông số kỹ thuật trước khi giao hàng.`,
    relatedProducts,
  }
}

export function getProductsByIds(ids) {
  const map = new Map(CATALOG_PRODUCTS.map((product) => [product.id, product]))
  return ids.map((id) => map.get(id)).filter(Boolean)
}

function parseCapacityToGb(raw) {
  if (!raw) return 0
  const text = String(raw).toUpperCase()
  const tbMatch = text.match(/(\d+(?:\.\d+)?)\s*TB/)
  if (tbMatch) return Number(tbMatch[1]) * 1024
  const gbMatch = text.match(/(\d+(?:\.\d+)?)\s*GB/)
  if (gbMatch) return Number(gbMatch[1])
  return 0
}

function parseNumeric(raw) {
  if (!raw) return 0
  const match = String(raw).replace(/\./g, '').match(/\d+(?:,\d+)?/)
  return match ? Number(match[0].replace(',', '.')) : 0
}

function parseBatteryMah(raw) {
  if (!raw) return 0
  const match = String(raw).match(/(\d+(?:\.\d+)?)\s*mAh/i)
  if (!match) return 0
  return Number(match[1].replace(/\./g, ''))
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

  const groups = [
    {
      title: 'Giá bán & Đánh giá',
      rows: [
        {
          key: 'price',
          label: 'Giá bán thấp nhất',
          tooltip: null,
          cells: baseVariants.map((variant, idx) => {
            const price = variant?.price ?? products[idx]?.minPrice ?? 0
            return price > 0 ? formatVnd(price) : 'Liên hệ'
          }),
          bestProductIds: findWinnerProductIds(
            products,
            baseVariants.map((variant, idx) => variant?.price ?? products[idx]?.minPrice ?? 0),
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
          cells: products.map((product) => product.specifications?.screen || '—'),
          bestProductIds: [],
        },
        {
          key: 'refreshRate',
          label: 'Tần số quét màn hình',
          tooltip: SPEC_TOOLTIPS.refreshRate,
          cells: products.map((product) => product.specifications?.refreshRate || '—'),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product) => parseNumeric(product.specifications?.refreshRate)),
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
          cells: products.map((product) => product.specifications?.chip || '—'),
          bestProductIds: [],
        },
        {
          key: 'ram',
          label: 'Dung lượng RAM',
          tooltip: SPEC_TOOLTIPS.ram,
          cells: products.map((product) => product.specifications?.ram || '—'),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product) => parseCapacityToGb(product.specifications?.ram)),
            'max',
          ),
        },
        {
          key: 'storage',
          label: 'Bộ nhớ tối đa',
          tooltip: SPEC_TOOLTIPS.storage,
          cells: products.map((product) => {
            const storages = [
              ...new Set((product.variants || []).map((variant) => variant.storage).filter(Boolean)),
            ]
            return storages.length > 0 ? storages.join(' / ') : product.specifications?.storage || '—'
          }),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product) =>
              Math.max(
                parseCapacityToGb(product.specifications?.storage),
                ...(product.variants || []).map((variant) => parseCapacityToGb(variant.storage)),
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
          cells: products.map((product) => product.specifications?.battery || '—'),
          bestProductIds: products.every((product) => parseBatteryMah(product.specifications?.battery) > 0)
            ? findWinnerProductIds(
                products,
                products.map((product) => parseBatteryMah(product.specifications?.battery)),
                'max',
              )
            : [],
        },
        {
          key: 'connectivity',
          label: 'Kết nối hỗ trợ',
          tooltip: SPEC_TOOLTIPS.connectivity,
          cells: products.map(
            (product) => readConnectivityList(product.specifications?.connectivity).join(' · ') || '—',
          ),
          bestProductIds: findWinnerProductIds(
            products,
            products.map((product) => readConnectivityList(product.specifications?.connectivity).length),
            'max',
          ),
        },
      ],
    },
  ]

  return groups.map((group) => ({
    ...group,
    rows: group.rows.map((row) => {
      const normalized = new Set(row.cells.map((cell) => String(cell).trim()))
      return {
        ...row,
        isDifferent: normalized.size > 1,
      }
    }),
  }))
}

export function searchProductSuggestions(query, limit = 5) {
  const normalized = normalizeVietnamese(query)
  if (!normalized) return { items: [], totalMatches: 0 }

  const matches = CATALOG_PRODUCTS.filter((product) => {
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
    return haystack.includes(normalized)
  }).sort((a, b) => {
    const nameStartsA = Number(normalizeVietnamese(a.name).startsWith(normalized))
    const nameStartsB = Number(normalizeVietnamese(b.name).startsWith(normalized))
    return nameStartsB - nameStartsA || b.soldCount - a.soldCount
  })

  return {
    totalMatches: matches.length,
    items: matches.slice(0, limit).map((product) => {
      const defaultVariant =
        product.variants.find((variant) => variant.stockQuantity > 0) || product.variants[0]
      return {
        id: product.id,
        name: product.name,
        slug: product.slug,
        brandName: product.brandName,
        categoryName: product.categoryName,
        thumbnailUrl: product.thumbnailUrl,
        defaultVariant,
        discountPercent: calcDiscountPercent(defaultVariant.price, defaultVariant.originalPrice),
      }
    }),
  }
}

export function enrichWishlistItems(storedItems) {
  const byId = new Map(CATALOG_PRODUCTS.map((product) => [product.id, product]))
  return storedItems
    .map((entry) => {
      const product = byId.get(entry.id)
      if (!product) return null
      const defaultVariant =
        product.variants.find((variant) => variant.stockQuantity > 0) || product.variants[0]
      const currentMinPrice = Math.min(...product.variants.map((variant) => variant.price))
      const priceDropFromSaved =
        entry.savedPrice && entry.savedPrice > currentMinPrice
          ? entry.savedPrice - currentMinPrice
          : 0
      const promoDiscount =
        defaultVariant.originalPrice && defaultVariant.originalPrice > defaultVariant.price
          ? defaultVariant.originalPrice - defaultVariant.price
          : 0

      return {
        ...product,
        defaultVariant,
        savedAt: entry.savedAt || null,
        savedPrice: entry.savedPrice || currentMinPrice,
        priceDropFromSaved,
        promoDiscount,
        hasStock: product.variants.some((variant) => variant.stockQuantity > 0),
      }
    })
    .filter(Boolean)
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
    if (!error.response) {
      return { source: 'local', product: getProductDetailBySlug(slug) }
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
  const variantPrices = variants.map((variant) => variant.price).filter(Number.isFinite)
  const currentMinPrice = variantPrices.length
    ? Math.min(...variantPrices)
    : product.minPrice ?? defaultVariant?.price ?? 0
  const priceDropFromSaved =
    entry.savedPrice && entry.savedPrice > currentMinPrice
      ? entry.savedPrice - currentMinPrice
      : 0
  const promoDiscount =
    defaultVariant?.originalPrice && defaultVariant.originalPrice > defaultVariant.price
      ? defaultVariant.originalPrice - defaultVariant.price
      : 0

  return {
    ...product,
    variants,
    defaultVariant,
    savedAt: entry.savedAt || null,
    savedPrice: entry.savedPrice || currentMinPrice,
    priceDropFromSaved,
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

export async function fetchWishlistProducts(storedItems, signal) {
  if (!Array.isArray(storedItems) || storedItems.length === 0) {
    return { source: 'api', items: [], failedCount: 0, notFoundCount: 0 }
  }

  const results = await Promise.allSettled(
    storedItems.map((entry) => fetchProductByIdFromApi(entry.id, signal)),
  )

  if (signal?.aborted) {
    throw new DOMException('Aborted', 'AbortError')
  }

  const hasNetworkError = results.some(
    (res) => res.status === 'rejected' && !isCanceledError(res.reason) && !res.reason?.response,
  )
  const hasAnyResponse = results.some((res) => res.status === 'fulfilled' || res.reason?.response)

  if (!hasAnyResponse && hasNetworkError) {
    return {
      source: 'local',
      items: enrichWishlistItems(storedItems),
      failedCount: 0,
      notFoundCount: 0,
    }
  }

  let failedCount = 0
  let notFoundCount = 0
  const items = storedItems.map((entry, idx) => {
    const res = results[idx]
    if (res.status === 'fulfilled' && res.value) {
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
    return { source: 'api', products: [], sameCategory: true }
  }

  if (cleanIds.length === 1) {
    try {
      const item = await fetchProductByIdFromApi(cleanIds[0], signal)
      return { source: 'api', products: item ? [item] : [], sameCategory: true }
    } catch (error) {
      if (isCanceledError(error)) throw error
      if (error.response?.status === 404) {
        return { source: 'api', products: [], sameCategory: true }
      }
      if (!error.response) {
        return { source: 'local', products: getProductsByIds(cleanIds), sameCategory: true }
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
    }
  } catch (error) {
    if (isCanceledError(error)) throw error
    if (error.response?.status === 404) {
      // Nếu có ID cũ không còn tồn tại trên DB, thử nạp từng sản phẩm còn hợp lệ
      const settled = await Promise.allSettled(
        cleanIds.map((id) => fetchProductByIdFromApi(id, signal)),
      )
      const validProducts = settled
        .filter((item) => item.status === 'fulfilled' && item.value)
        .map((item) => item.value)
      return { source: 'api', products: validProducts, sameCategory: true }
    }
    if (!error.response) {
      return { source: 'local', products: getProductsByIds(cleanIds), sameCategory: true }
    }
    throw error
  }
}

export async function fetchComparePresetProducts(preset, signal) {
  const category = preset.id === 'laptop-lineup' ? 'laptop' : 'dien-thoai'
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
    if (!error.response) {
      return getProductsByIds(preset.productIds)
    }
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
    if (!error.response) {
      return { ...searchProductSuggestions(cleanQuery, limit), source: 'local' }
    }
    throw error
  }
}
