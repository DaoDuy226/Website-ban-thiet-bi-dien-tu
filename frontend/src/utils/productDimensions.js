import {
  FORM_FACTOR_LABELS,
  formatDimensionsSummary,
  formatMmValue,
  formatWeightSummary,
  sanitizeColorHex,
} from './trueScale.js'

export const MAX_DIMENSION_MM = 1000

const SIDE_FIELDS = [
  { key: 'widthMm', label: 'Chiều rộng', unit: ' mm', max: MAX_DIMENSION_MM },
  { key: 'heightMm', label: 'Chiều cao', unit: ' mm', max: MAX_DIMENSION_MM },
  { key: 'thicknessMm', label: 'Độ dày', unit: ' mm', max: MAX_DIMENSION_MM },
]
const OPTIONAL_FIELDS = [
  { key: 'weightG', label: 'Trọng lượng', unit: ' g', max: 100000 },
  { key: 'screenInch', label: 'Kích thước màn hình', unit: ' inch', max: 100 },
]

function readNumber(value, max) {
  if (typeof value !== 'number' && typeof value !== 'string') return null
  const text = String(value).trim()
  if (!text) return null
  const number = Number(text)
  return Number.isFinite(number) && number > 0 && number <= max ? number : null
}

/** Đọc `dimensions` từ API. Thiếu hoặc sai một trong ba chiều thì coi như chưa có số đo. */
export function parseProductDimensions(raw) {
  if (!raw || typeof raw !== 'object') return null
  const result = {}
  for (const field of SIDE_FIELDS) {
    const value = readNumber(raw[field.key], field.max)
    if (value === null) return null
    result[field.key] = value
  }
  for (const field of OPTIONAL_FIELDS) {
    result[field.key] = readNumber(raw[field.key], field.max)
  }
  result.formFactor = Object.hasOwn(FORM_FACTOR_LABELS, raw.formFactor) ? raw.formFactor : null
  return result
}

/** Chuẩn hóa các trường TrueScale/3D của sản phẩm (dimensions, colorHex) trước khi đưa vào component. */
export function normalizeTrueScaleFields(product) {
  if (!product || typeof product !== 'object') return product
  const normalizeVariant = (variant) =>
    variant && { ...variant, colorHex: sanitizeColorHex(variant.colorHex) ?? null }
  const result = { ...product, dimensions: parseProductDimensions(product.dimensions) }
  if (Array.isArray(product.variants)) result.variants = product.variants.map(normalizeVariant)
  if (product.defaultVariant) result.defaultVariant = normalizeVariant(product.defaultVariant)
  return result
}

export function getSizeText(product) {
  return formatDimensionsSummary(product?.dimensions)
}

export function getWeightText(product) {
  return formatWeightSummary(product?.dimensions?.weightG)
}

/** Dòng thông số cho trang chi tiết, rỗng nếu sản phẩm chưa có số đo. */
export function buildDimensionRows(product) {
  const { dimensions } = product ?? {}
  if (!dimensions) return []
  return [
    { key: 'dimensions', label: 'Kích thước (D × R × dày)', value: getSizeText(product), tooltip: null },
    { key: 'dimensionWeight', label: 'Trọng lượng', value: getWeightText(product), tooltip: null },
  ].filter((row) => row.value)
}

/** Giá trị ban đầu cho các ô số đo trong form admin. */
export function dimensionsToForm(dimensions) {
  const parsed = parseProductDimensions(dimensions)
  if (!parsed) return {}
  return Object.fromEntries(
    Object.entries(parsed).map(([key, value]) => [key, value === null ? '' : String(value)]),
  )
}

/**
 * Kiểm tra số đo trong form admin. Để trống mọi ô số thì trả `dimensions: null`
 * (sản phẩm không có số đo); đã nhập thì phải đủ ba chiều.
 */
export function validateAndSerializeDimensions(form) {
  const read = (key) => String(form?.[key] ?? '').trim()
  const fields = [...SIDE_FIELDS, ...OPTIONAL_FIELDS]
  if (fields.every((field) => !read(field.key))) return { ok: true, dimensions: null }

  const dimensions = {}
  for (const field of fields) {
    const text = read(field.key)
    if (!text) {
      if (SIDE_FIELDS.includes(field)) {
        return { ok: false, error: `Vui lòng nhập ${field.label.toLowerCase()}. Số đo cần đủ rộng, cao và dày.` }
      }
      dimensions[field.key] = null
      continue
    }
    const value = readNumber(text, field.max)
    if (value === null) {
      return {
        ok: false,
        error: `${field.label} phải lớn hơn 0 và tối đa ${formatMmValue(field.max)}${field.unit}.`,
      }
    }
    dimensions[field.key] = value
  }
  dimensions.formFactor = read('formFactor') || null
  return { ok: true, dimensions }
}
