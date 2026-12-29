const DEFAULT_API_ORIGIN = 'https://localhost:7140'
const ALLOWED_IMAGE_MIME_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp'])

function resolveApiOrigin(apiBaseUrl) {
  try {
    return new URL(apiBaseUrl || DEFAULT_API_ORIGIN).origin
  } catch {
    return DEFAULT_API_ORIGIN
  }
}

export function toStoredImagePath(value, apiBaseUrl) {
  const trimmed = String(value ?? '').trim()
  if (!trimmed) return ''
  if (trimmed.startsWith('/uploads/')) return trimmed

  try {
    const parsed = new URL(trimmed)
    if (
      (parsed.protocol === 'http:' || parsed.protocol === 'https:') &&
      parsed.pathname.startsWith('/uploads/')
    ) {
      const apiOrigin = resolveApiOrigin(apiBaseUrl)
      if (
        parsed.origin === apiOrigin ||
        parsed.hostname === 'localhost' ||
        parsed.hostname === '127.0.0.1'
      ) {
        return parsed.pathname
      }
    }
  } catch {
    // Keep non-URL string as-is for server-side validation.
  }

  return trimmed
}

export function resolveAdminImagePreview(value, apiBaseUrl) {
  const trimmed = String(value ?? '').trim()
  if (!trimmed) return ''
  if (trimmed.startsWith('/uploads/')) {
    return `${resolveApiOrigin(apiBaseUrl)}${trimmed}`
  }
  return trimmed
}

export function sameImageReference(first, second, apiBaseUrl) {
  const a = toStoredImagePath(first, apiBaseUrl)
  const b = toStoredImagePath(second, apiBaseUrl)
  return Boolean(a && b && a === b)
}

export function specsObjectToRows(specs) {
  if (!specs || typeof specs !== 'object' || Array.isArray(specs)) return []
  return Object.entries(specs).map(([key, value], idx) => {
    if (typeof value === 'boolean') {
      return { localKey: `spec-${idx}-${key}`, key, value: value ? 'true' : 'false', valueType: 'boolean' }
    }
    if (typeof value === 'number') {
      return { localKey: `spec-${idx}-${key}`, key, value: String(value), valueType: 'number' }
    }
    if (value !== null && typeof value === 'object') {
      return { localKey: `spec-${idx}-${key}`, key, value: JSON.stringify(value), valueType: 'json' }
    }
    return { localKey: `spec-${idx}-${key}`, key, value: value === null || value === undefined ? '' : String(value), valueType: 'string' }
  })
}

export function validateAndSerializeSpecRows(rows) {
  const result = {}
  const seenKeys = new Map()

  for (let idx = 0; idx < (rows || []).length; idx += 1) {
    const row = rows[idx]
    const key = String(row?.key ?? '').trim()
    const rawValue = String(row?.value ?? '').trim()

    if (!key && !rawValue) continue
    if (!key && rawValue) {
      return { ok: false, error: `Dòng thông số số ${idx + 1} chưa nhập tên thông số.` }
    }
    if (key && !rawValue) {
      return { ok: false, error: `Thông số “${key}” chưa có giá trị.` }
    }

    const loweredKey = key.toLowerCase()
    if (seenKeys.has(loweredKey)) {
      return { ok: false, error: `Tên thông số “${key}” bị trùng lặp. Vui lòng gộp hoặc đổi tên.` }
    }
    seenKeys.set(loweredKey, key)

    const valueType = row?.valueType || 'string'
    if (valueType === 'json') {
      try {
        const parsed = JSON.parse(rawValue)
        if (parsed === null || typeof parsed !== 'object') {
          return {
            ok: false,
            error: `Thông số “${key}” cần định dạng mảng hoặc đối tượng JSON hợp lệ (ví dụ: ["5G", "Wi-Fi 7"]).`,
          }
        }
        result[key] = parsed
      } catch {
        return {
          ok: false,
          error: `Thông số “${key}” cần định dạng JSON hợp lệ (ví dụ: ["5G", "Wi-Fi 7"]).`,
        }
      }
      continue
    }

    if (valueType === 'boolean') {
      const loweredVal = rawValue.toLowerCase()
      if (loweredVal === 'true' || loweredVal === 'false') {
        result[key] = loweredVal === 'true'
      } else {
        result[key] = rawValue
      }
      continue
    }

    if (valueType === 'number') {
      const numeric = Number(rawValue)
      result[key] = Number.isFinite(numeric) ? numeric : rawValue
      continue
    }

    result[key] = rawValue
  }

  return {
    ok: true,
    specifications: Object.keys(result).length > 0 ? result : null,
  }
}

export function collectDescendantCategoryIds(categories, rootId) {
  const numericRoot = Number(rootId)
  const excluded = new Set()
  if (!Number.isInteger(numericRoot) || numericRoot <= 0) return excluded

  const childrenByParent = new Map()
  for (const item of categories || []) {
    const parentId = item?.parentId === null || item?.parentId === undefined ? null : Number(item.parentId)
    if (parentId === null || !Number.isInteger(parentId)) continue
    if (!childrenByParent.has(parentId)) childrenByParent.set(parentId, [])
    childrenByParent.get(parentId).push(Number(item.id))
  }

  const stack = [numericRoot]
  while (stack.length > 0) {
    const current = stack.pop()
    if (excluded.has(current)) continue
    excluded.add(current)
    for (const childId of childrenByParent.get(current) || []) {
      if (!excluded.has(childId)) stack.push(childId)
    }
  }
  return excluded
}

export function validateImageFiles(files, { maxFiles = 10, maxBytes = 5 * 1024 * 1024 } = {}) {
  const list = Array.from(files || [])
  if (list.length === 0) {
    return { ok: false, error: 'Vui lòng chọn ít nhất một file ảnh.' }
  }
  if (list.length > maxFiles) {
    return { ok: false, error: `Mỗi lần chỉ được tải lên tối đa ${maxFiles} ảnh.` }
  }
  const maxMb = Math.round((maxBytes / (1024 * 1024)) * 10) / 10
  for (const file of list) {
    const name = file?.name || 'Ảnh'
    const mime = String(file?.type ?? '').toLowerCase()
    if (!ALLOWED_IMAGE_MIME_TYPES.has(mime)) {
      return { ok: false, error: `File “${name}” không đúng định dạng (chỉ hỗ trợ JPG, PNG, WebP).` }
    }
    if (!file?.size || file.size <= 0) {
      return { ok: false, error: `File “${name}” rỗng hoặc không hợp lệ.` }
    }
    if (file.size > maxBytes) {
      return { ok: false, error: `File “${name}” vượt quá dung lượng tối đa ${maxMb} MB.` }
    }
  }
  return { ok: true }
}
