import { apiClient } from '../api/client'

const adminPath = '/admin/banners'

export async function getBanners({ admin = false, signal } = {}) {
  const { data } = await apiClient.get(admin ? adminPath : '/banners', { signal })
  return [...data].sort((left, right) => left.sortOrder - right.sortOrder)
}

export function saveBanner(id, values) {
  return id == null ? apiClient.post(adminPath, values) : apiClient.put(`${adminPath}/${id}`, values)
}

export function reorderBanners(items) {
  return apiClient.put(`${adminPath}/order`, { ids: items.map(({ id }) => id) })
}

export function setBannerActive(id, isActive) {
  return apiClient.patch(`${adminPath}/${id}/active`, { isActive })
}

export function deleteBanner(id) {
  return apiClient.delete(`${adminPath}/${id}`)
}

export async function uploadBannerImage(file, signal) {
  const body = new FormData()
  body.append('file', file)
  const { data } = await apiClient.post(`${adminPath}/image`, body, { signal, headers: { 'Content-Type': undefined } })
  return data
}

export function bannerLink(value) {
  if (typeof value !== 'string' || !value || /[\\\s]/.test(value) || [...value].some((char) => char.charCodeAt(0) < 32)) return undefined
  if (value.startsWith('/') && !value.startsWith('//')) return value
  try {
    const url = new URL(value)
    return ['http:', 'https:'].includes(url.protocol) ? url.href : undefined
  } catch {
    return undefined
  }
}
