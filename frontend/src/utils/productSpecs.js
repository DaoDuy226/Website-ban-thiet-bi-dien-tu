const CANONICAL_SPEC_ALIASES = {
  screen: ['screen', 'man hinh', 'display'],
  refreshRate: ['refreshrate', 'refresh rate', 'tan so quet'],
  chip: ['chip', 'cpu', 'bo xu ly', 'vi xu ly', 'processor'],
  ram: ['ram', 'bo nho ram'],
  storage: ['storage', 'bo nho trong', 'o cung', 'rom'],
  battery: ['battery', 'pin', 'pin & sac', 'thoi luong pin', 'dung luong pin'],
  connectivity: ['connectivity', 'ket noi'],
}

const EXTRA_SPEC_LABELS = {
  camera: 'Camera',
  os: 'Hệ điều hành',
  weight: 'Trọng lượng',
  gpu: 'Đồ họa (GPU)',
  ports: 'Cổng kết nối',
  audio: 'Âm thanh',
  waterResistance: 'Kháng nước / bụi',
}

const COLOR_SWATCH_PATTERNS = [
  { hex: '#1E293B', matches: ['titan den', 'den', 'black', 'midnight', 'graphite', 'space black'] },
  { hex: '#7DA0B8', matches: ['titan bac xanh', 'xanh bac'] },
  { hex: '#7C818A', matches: ['titan tu nhien', 'titan xam', 'xam khong gian', 'xam', 'gray', 'grey'] },
  { hex: '#F1F5F9', matches: ['titan trang', 'trang', 'white', 'starlight'] },
  { hex: '#CBD5E1', matches: ['bac', 'silver'] },
  { hex: '#2563EB', matches: ['xanh duong', 'ultramarine', 'blue', 'xanh'] },
  { hex: '#10B981', matches: ['xanh la', 'green', 'mint'] },
  { hex: '#8B5CF6', matches: ['tim', 'purple', 'violet'] },
  { hex: '#DC2626', matches: ['do', 'red'] },
  { hex: '#EC4899', matches: ['hong', 'pink', 'rose'] },
  { hex: '#D97706', matches: ['vang', 'gold', 'yellow'] },
  { hex: '#EA580C', matches: ['cam', 'orange'] },
]

const NORMALIZED_ALIAS_TO_CANONICAL = new Map()
for (const [canonicalKey, aliases] of Object.entries(CANONICAL_SPEC_ALIASES)) {
  for (const alias of aliases) {
    NORMALIZED_ALIAS_TO_CANONICAL.set(alias, canonicalKey)
  }
}

export function normalizeSpecKey(key) {
  return String(key ?? '')
    .trim()
    .toLowerCase()
    .replace(/đ/g, 'd')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/_/g, ' ')
    .replace(/\s+/g, ' ')
}

export function formatSpecValue(value) {
  if (value === null || value === undefined) return ''
  if (Array.isArray(value)) {
    return value
      .map((item) => formatSpecValue(item))
      .filter(Boolean)
      .join(', ')
  }
  if (typeof value === 'boolean') return value ? 'Có' : 'Không'
  if (typeof value === 'number') return Number.isFinite(value) ? String(value) : ''
  if (typeof value === 'object') return ''
  return String(value).trim()
}

export function readConnectivityList(raw) {
  const tokens = Array.isArray(raw)
    ? raw.map((item) => formatSpecValue(item))
    : typeof raw === 'string' && raw.trim()
      ? raw.split(/[·,;/]/)
      : []

  const seen = new Set()
  const result = []
  for (const token of tokens) {
    const cleaned = String(token ?? '').trim()
    if (!cleaned) continue
    const lowered = cleaned.toLowerCase()
    if (seen.has(lowered)) continue
    seen.add(lowered)
    result.push(cleaned)
  }
  return result
}

export function getCanonicalSpecs(specifications) {
  const canonical = {
    screen: '',
    refreshRate: '',
    chip: '',
    ram: '',
    storage: '',
    battery: '',
    connectivity: '',
  }
  const consumedKeys = new Set()
  const extras = []
  const rawConnectivityValues = []

  if (!specifications || typeof specifications !== 'object' || Array.isArray(specifications)) {
    return { canonical, consumedKeys, extras }
  }

  for (const [rawKey, rawValue] of Object.entries(specifications)) {
    const formatted = formatSpecValue(rawValue)
    if (!formatted) continue

    const normalized = normalizeSpecKey(rawKey)
    const canonicalKey = NORMALIZED_ALIAS_TO_CANONICAL.get(normalized)

    if (canonicalKey) {
      consumedKeys.add(rawKey)
      if (canonicalKey === 'connectivity') {
        rawConnectivityValues.push(...readConnectivityList(rawValue))
      } else if (!canonical[canonicalKey]) {
        canonical[canonicalKey] = formatted
      }
      continue
    }

    extras.push({
      key: `extra_${rawKey}`,
      rawKey,
      label: EXTRA_SPEC_LABELS[rawKey] || rawKey,
      value: formatted,
    })
  }

  if (rawConnectivityValues.length > 0) {
    canonical.connectivity = readConnectivityList(rawConnectivityValues).join(', ')
  }

  if (!canonical.refreshRate && canonical.screen) {
    const hzMatch = canonical.screen.match(/\b(\d{2,3})\s*Hz\b/i)
    if (hzMatch) {
      canonical.refreshRate = `${hzMatch[1]}Hz`
    }
  }

  return { canonical, consumedKeys, extras }
}

function shortenPillText(text, maxLength = 26) {
  const cleaned = String(text ?? '').trim()
  if (!cleaned) return ''
  const firstSegment = cleaned.split(/[;,]/)[0].trim()
  const candidate = firstSegment.length <= maxLength ? firstSegment : cleaned
  if (candidate.length <= maxLength) return candidate
  return `${candidate.slice(0, maxLength - 1).trim()}…`
}

export function extractProductHighlights(product) {
  if (Array.isArray(product?.highlights) && product.highlights.length > 0) {
    return product.highlights
  }

  const { canonical, extras } = getCanonicalSpecs(product?.specifications)
  const pills = []
  const seen = new Set()

  function pushPill(value) {
    const text = String(value ?? '').trim()
    if (!text) return
    const key = text.toLowerCase()
    if (seen.has(key) || pills.length >= 3) return
    seen.add(key)
    pills.push(text)
  }

  if (canonical.screen) {
    const inchMatch = canonical.screen.match(/(\d+(?:\.\d+)?)\s*inch/i)
    pushPill(inchMatch ? `${inchMatch[1]} inch` : shortenPillText(canonical.screen, 22))
  }
  if (canonical.ram) {
    const ramShort = canonical.ram.split(/\s+(?:DDR|LPDDR)/i)[0].trim()
    pushPill(/^ram\b/i.test(ramShort) ? ramShort : `RAM ${ramShort}`)
  }
  if (canonical.refreshRate) {
    pushPill(canonical.refreshRate)
  }
  if (pills.length < 3 && canonical.chip) {
    const chipShort = canonical.chip.replace(/\([^)]*\)/g, '').trim()
    pushPill(shortenPillText(chipShort, 26))
  }
  if (pills.length < 3 && canonical.battery) {
    const batteryShort = canonical.battery.replace(/\([^)]*\)/g, '').trim()
    pushPill(shortenPillText(batteryShort, 26))
  }
  for (const extra of extras) {
    if (pills.length >= 3) break
    const compact = shortenPillText(extra.value.replace(/\([^)]*\)/g, '').trim(), 26)
    pushPill(compact)
  }

  return pills
}

export function extractQuickSpecs(product) {
  const { canonical, extras } = getCanonicalSpecs(product?.specifications)
  const items = [
    { label: 'Màn hình', value: canonical.screen },
    { label: 'Vi xử lý', value: canonical.chip },
    { label: 'RAM', value: canonical.ram },
    { label: 'Pin & Sạc', value: canonical.battery },
  ].filter((item) => item.value)

  if (items.length < 4 && canonical.connectivity) {
    items.push({ label: 'Kết nối', value: canonical.connectivity })
  }

  for (const extra of extras) {
    if (items.length >= 4) break
    items.push({ label: extra.label, value: extra.value })
  }

  return items.slice(0, 4)
}

function matchesColorToken(normalizedName, token) {
  const escaped = token.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  return new RegExp(`(?:^|\\s)${escaped}(?:\\s|$)`).test(normalizedName)
}

export function resolveColorSwatchHex(colorName, colorHex) {
  if (typeof colorHex === 'string' && /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.test(colorHex.trim())) {
    return colorHex.trim()
  }

  const normalized = normalizeSpecKey(colorName)
  if (!normalized) return '#64748B'

  for (const entry of COLOR_SWATCH_PATTERNS) {
    if (entry.matches.some((token) => matchesColorToken(normalized, token))) {
      return entry.hex
    }
  }
  return '#64748B'
}

export function parseMaxCapacityToGb(raw) {
  const text = String(raw ?? '')
  let maxGb = 0
  for (const match of text.matchAll(/(\d+(?:\.\d+)?)\s*(TB|GB)/gi)) {
    const numeric = Number(match[1])
    if (!Number.isFinite(numeric)) continue
    const gb = match[2].toUpperCase() === 'TB' ? numeric * 1024 : numeric
    if (gb > maxGb) maxGb = gb
  }
  return maxGb
}

export function parseComparableBattery(raw) {
  const text = String(raw ?? '')
  if (!text) return null

  const mahMatches = [...text.matchAll(/(\d+(?:[.,]\d{3})*|\d+(?:\.\d+)?)\s*mAh/gi)]
  if (mahMatches.length > 0) {
    const maxVal = Math.max(
      ...mahMatches.map((m) => Number(m[1].replace(/\.(?=\d{3}(?:\D|$))/g, '').replace(',', '.'))),
    )
    if (Number.isFinite(maxVal) && maxVal > 0) return { unit: 'mAh', value: maxVal }
  }

  const whMatches = [...text.matchAll(/(\d+(?:\.\d+)?)\s*Wh/gi)]
  if (whMatches.length > 0) {
    const maxVal = Math.max(...whMatches.map((m) => Number(m[1])))
    if (Number.isFinite(maxVal) && maxVal > 0) return { unit: 'Wh', value: maxVal }
  }

  const hourMatches = [...text.matchAll(/(\d+(?:\.\d+)?)\s*(?:giờ|gio|hours?|h)(?=$|[\s.,;:)/])/gi)]
  if (hourMatches.length > 0) {
    const maxVal = Math.max(...hourMatches.map((m) => Number(m[1])))
    if (Number.isFinite(maxVal) && maxVal > 0) return { unit: 'hours', value: maxVal }
  }

  return null
}
