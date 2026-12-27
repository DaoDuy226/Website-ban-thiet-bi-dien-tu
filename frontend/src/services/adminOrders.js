import { useEffect, useState } from 'react'
import { apiClient } from '../api/client'

export function adminRequestError(error) {
  const { status, data } = error.response ?? {}
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.'
  if (status === 403) return 'Bạn không có quyền thực hiện thao tác này.'
  return data?.detail || 'Không thể kết nối với máy chủ. Vui lòng thử lại.'
}

export function useAdminQuery(path, query = '') {
  const url = query ? path + '?' + query : path
  const [attempt, setAttempt] = useState(0)
  const [response, setResponse] = useState(null)

  useEffect(() => {
    if (!url) return
    const controller = new AbortController()
    apiClient.get(url, { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted) setResponse({ url, attempt, data })
      })
      .catch((error) => {
        if (!controller.signal.aborted) setResponse({ url, attempt, error })
      })
    return () => controller.abort()
  }, [url, attempt])

  const current = response?.url === url && response.attempt === attempt ? response : null

  return {
    data: current?.data,
    error: current?.error,
    reload: () => setAttempt((value) => value + 1),
    replaceData: (data) => setResponse({ url, attempt, data }),
  }
}

export async function updateAdminOrderStatus(orderId, expectedOrderStatus, orderStatus) {
  const { data } = await apiClient.patch('/admin/orders/' + orderId + '/status', { expectedOrderStatus, orderStatus })
  return data
}
