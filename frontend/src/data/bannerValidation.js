export const bannerFieldLengths = { title: 150, subtitle: 300, imageUrl: 500, linkUrl: 500 }

const bannerImageTypes = new Set(['image/jpeg', 'image/png', 'image/webp'])

export function bannerImagePreview(value, apiBase, pageUrl) {
  if (typeof value !== 'string' || !value || /[\s\\]/.test(value)) return undefined
  try {
    if (value.startsWith('/uploads/')) {
      if (value.includes('..') || value.includes('//')) return undefined
      return new URL(value, new URL(apiBase, pageUrl)).href
    }
    const url = new URL(value)
    return ['https:', 'http:'].includes(url.protocol) ? url.href : undefined
  } catch {
    return undefined
  }
}

export function validateBannerUpload(file) {
  if (!file || file.size <= 0) return 'Hãy chọn một ảnh không rỗng.'
  if (file.size > 5 * 1024 * 1024) return 'Ảnh banner không được vượt quá 5 MB.'
  if (!bannerImageTypes.has(file.type)) return 'Chỉ chọn ảnh JPG, PNG hoặc WebP.'
  return ''
}
