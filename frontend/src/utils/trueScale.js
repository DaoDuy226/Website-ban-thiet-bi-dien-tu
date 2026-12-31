export const PX_PER_MM_STORAGE_KEY = 'mach_px_per_mm'
export const DEFAULT_PX_PER_MM = 96 / 25.4
export const MIN_PX_PER_MM = 1.5
export const MAX_PX_PER_MM = 12
export const MAX_TRUE_SCALE_DEVICES = 4

export const DEVICE_COLORS = ['#2563eb', '#db2777', '#059669', '#ea580c']

export const REFERENCE_OBJECTS = {
  card: {
    id: 'card',
    widthMm: 85.6,
    heightMm: 53.98,
    label: 'Thẻ ATM / Thẻ sinh viên',
    shortLabel: '85.6 × 53.98 mm',
  },
  a4: {
    id: 'a4',
    widthMm: 210,
    heightMm: 297,
    label: 'Giấy A4',
    shortLabel: '210 × 297 mm',
  },
}

export const FORM_FACTOR_LABELS = {
  phone: 'Điện thoại',
  laptop: 'Laptop',
  tablet: 'Máy tính bảng',
  watch: 'Đồng hồ',
  accessory: 'Phụ kiện',
}

export function clampPxPerMm(value) {
  const numeric = Number(value)
  if (!Number.isFinite(numeric)) return DEFAULT_PX_PER_MM
  return Math.min(MAX_PX_PER_MM, Math.max(MIN_PX_PER_MM, numeric))
}

export function readStoredPxPerMm(storage = typeof localStorage !== 'undefined' ? localStorage : null) {
  if (!storage) return { scale: DEFAULT_PX_PER_MM, calibrated: false }
  try {
    const raw = storage.getItem(PX_PER_MM_STORAGE_KEY)
    if (raw === null || raw === '') return { scale: DEFAULT_PX_PER_MM, calibrated: false }
    const parsed = Number(raw)
    if (Number.isFinite(parsed) && parsed >= MIN_PX_PER_MM && parsed <= MAX_PX_PER_MM) {
      return { scale: parsed, calibrated: true }
    }
  } catch {
    // Hoạt động bình thường khi trình duyệt chặn localStorage
  }
  return { scale: DEFAULT_PX_PER_MM, calibrated: false }
}

export function writeStoredPxPerMm(
  value,
  storage = typeof localStorage !== 'undefined' ? localStorage : null,
) {
  const isDefault = value === null || value === undefined || Math.abs(Number(value) - DEFAULT_PX_PER_MM) < 0.0005
  const nextScale = isDefault ? DEFAULT_PX_PER_MM : clampPxPerMm(value)
  if (storage) {
    try {
      if (isDefault) {
        storage.removeItem(PX_PER_MM_STORAGE_KEY)
      } else {
        storage.setItem(PX_PER_MM_STORAGE_KEY, String(Number(nextScale.toFixed(4))))
      }
    } catch {
      // Giữ trạng thái hiệu chuẩn trong phiên hiện tại nếu storage bị chặn
    }
  }
  return { scale: nextScale, calibrated: !isDefault }
}

function toPositiveNumber(value) {
  if (value === null || value === undefined || value === '') return null
  const num = Number(value)
  return Number.isFinite(num) && num > 0 ? num : null
}

export function normalizeDeviceDimensions(dimensions) {
  if (!dimensions || typeof dimensions !== 'object') return null
  const widthMm = toPositiveNumber(dimensions.widthMm)
  const heightMm = toPositiveNumber(dimensions.heightMm)
  if (!widthMm || !heightMm) return null

  const thicknessMm = toPositiveNumber(dimensions.thicknessMm)
  const weightG = toPositiveNumber(dimensions.weightG)
  const screenInch = toPositiveNumber(dimensions.screenInch)
  const rawFormFactor = typeof dimensions.formFactor === 'string' ? dimensions.formFactor.trim().toLowerCase() : ''
  const formFactor = Object.hasOwn(FORM_FACTOR_LABELS, rawFormFactor) ? rawFormFactor : 'accessory'

  return {
    widthMm,
    heightMm,
    thicknessMm,
    weightG,
    screenInch,
    formFactor,
  }
}

export function formatMmValue(value) {
  if (!Number.isFinite(value)) return ''
  return Number(value.toFixed(2)).toString()
}

export function formatDimensionsSummary(dimensions) {
  const normalized = normalizeDeviceDimensions(dimensions)
  if (!normalized) return ''
  const base = `${formatMmValue(normalized.heightMm)} × ${formatMmValue(normalized.widthMm)}`
  return normalized.thicknessMm ? `${base} × ${formatMmValue(normalized.thicknessMm)} mm` : `${base} mm`
}

export function formatWeightSummary(weightG) {
  const num = toPositiveNumber(weightG)
  if (!num) return ''
  if (num >= 1000) {
    return `${Number((num / 1000).toFixed(2))} kg (${Math.round(num)} g)`
  }
  return `${Number(num.toFixed(1))} g`
}

export function chooseRulerStep(maxMm) {
  if (maxMm <= 120) return 10
  if (maxMm <= 260) return 20
  return 50
}

export function computeTrueScaleLayout({ devices = [], mode = 'side', referenceId = '' } = {}) {
  const chosen = (Array.isArray(devices) ? devices : []).slice(0, MAX_TRUE_SCALE_DEVICES)
  const measured = []
  const unmeasured = []

  chosen.forEach((device, index) => {
    const normalized = normalizeDeviceDimensions(device?.dimensions)
    if (!normalized) {
      unmeasured.push({ id: device?.id ?? `unmeasured-${index}`, name: device?.name || `Thiết bị #${index + 1}` })
      return
    }
    measured.push({
      id: device?.id ?? `device-${index}`,
      name: device?.name || `Thiết bị #${index + 1}`,
      color: DEVICE_COLORS[index % DEVICE_COLORS.length],
      ...normalized,
    })
  })

  const reference = Object.hasOwn(REFERENCE_OBJECTS, referenceId) ? REFERENCE_OBJECTS[referenceId] : null
  const isSideMode = mode !== 'overlay'

  const marginLeft = 18
  const marginTop = 12
  const marginRight = 14
  const marginBottom = 18
  const deviceGap = 10
  const thicknessGap = 3

  const maxHeightMm = Math.max(0, ...measured.map((item) => item.heightMm), reference?.heightMm ?? 0)
  const baselineY = marginTop + maxHeightMm

  let cursorX = marginLeft + 6
  const placedDevices = []

  if (isSideMode) {
    for (const item of measured) {
      const hasThickness = Boolean(item.thicknessMm)
      const frontX = cursorX
      const sideX = hasThickness ? frontX + item.widthMm + thicknessGap : null
      const footprintWidth = item.widthMm + (hasThickness ? thicknessGap + item.thicknessMm : 0)

      placedDevices.push({
        ...item,
        frontX,
        frontY: baselineY - item.heightMm,
        sideX,
        sideY: hasThickness ? baselineY - item.heightMm : null,
      })

      cursorX += footprintWidth + deviceGap
    }
  } else if (measured.length > 0) {
    const maxWidthMm = Math.max(...measured.map((item) => item.widthMm))
    const centerX = cursorX + maxWidthMm / 2
    for (const item of measured) {
      placedDevices.push({
        ...item,
        frontX: centerX - item.widthMm / 2,
        frontY: baselineY - item.heightMm,
        sideX: null,
        sideY: null,
      })
    }
    cursorX += maxWidthMm + deviceGap
  }

  const placedReference = reference
    ? {
        ...reference,
        x: cursorX,
        y: baselineY - reference.heightMm,
      }
    : null

  const contentRight = placedReference
    ? placedReference.x + placedReference.widthMm
    : placedDevices.length > 0
      ? cursorX - deviceGap
      : marginLeft + 40

  const viewWidthMm = Math.ceil(contentRight + marginRight)
  const viewHeightMm = Math.ceil(baselineY + marginBottom)
  const xSpanMm = Math.max(0, viewWidthMm - marginLeft - marginRight)
  const xStepMm = chooseRulerStep(xSpanMm)
  const yStepMm = chooseRulerStep(maxHeightMm)

  const xTicks = []
  for (let mm = 0; mm <= xSpanMm; mm += xStepMm) {
    xTicks.push({ mm, x: marginLeft + mm })
  }
  const yTicks = []
  for (let mm = 0; mm <= maxHeightMm; mm += yStepMm) {
    yTicks.push({ mm, y: baselineY - mm })
  }

  return {
    mode: isSideMode ? 'side' : 'overlay',
    chosenCount: chosen.length,
    measured: placedDevices,
    unmeasured,
    reference: placedReference,
    viewWidthMm,
    viewHeightMm,
    marginLeft,
    marginTop,
    marginRight,
    baselineY,
    xTicks,
    yTicks,
  }
}

export function sortViewerImages(images) {
  if (!Array.isArray(images)) return []
  return images
    .map((item, idx) => ({ item, idx }))
    .filter(({ item }) => item && typeof item.url === 'string' && item.url.trim().length > 0)
    .sort((a, b) => {
      const orderA = Number.isFinite(Number(a.item.sortOrder)) ? Number(a.item.sortOrder) : a.idx
      const orderB = Number.isFinite(Number(b.item.sortOrder)) ? Number(b.item.sortOrder) : b.idx
      if (orderA !== orderB) return orderA - orderB
      return a.idx - b.idx
    })
    .map(({ item }) => item)
}

export function sanitizeColorHex(colorHex) {
  if (typeof colorHex !== 'string') return undefined
  const trimmed = colorHex.trim()
  if (/^#[\da-f]{6}$/i.test(trimmed)) return trimmed
  if (/^#[\da-f]{3}$/i.test(trimmed)) {
    const [, r, g, b] = trimmed
    return `#${r}${r}${g}${g}${b}${b}`
  }
  return undefined
}

export function computeTilt({ clientX, clientY, rect, maxDeg = 10, reducedMotion = false }) {
  if (reducedMotion || !rect || rect.width <= 0 || rect.height <= 0) {
    return { rotateX: 0, rotateY: 0, glareX: 50, glareY: 50 }
  }
  const nx = Math.max(-1, Math.min(1, ((clientX - rect.left) / rect.width - 0.5) * 2))
  const ny = Math.max(-1, Math.min(1, ((clientY - rect.top) / rect.height - 0.5) * 2))
  return {
    rotateX: Number((-ny * maxDeg).toFixed(2)),
    rotateY: Number((nx * maxDeg).toFixed(2)),
    glareX: Number((((nx + 1) * 50)).toFixed(2)),
    glareY: Number((((ny + 1) * 50)).toFixed(2)),
  }
}
