import { useEffect, useState } from 'react'
import { apiClient, getAccessToken, useAccessToken } from '../api/client'

export function adminRequestError(error) {
  const { status, data } = error.response ?? {}
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.'
  if (status === 403) return 'Bạn không có quyền thực hiện thao tác này.'
  if (typeof data?.detail === 'string' && data.detail.trim()) return data.detail
  if (typeof data?.title === 'string' && data.title.trim()) return data.title
  if (status === 404) return 'Không tìm thấy dữ liệu được yêu cầu.'
  if (status === 429) return 'Quá nhiều yêu cầu. Hãy chờ một lúc rồi thử lại.'
  if (status >= 500) return 'Máy chủ đang gặp lỗi. Vui lòng thử lại.'
  if (status) return 'Không thể thực hiện yêu cầu (HTTP ' + status + ').'
  return 'Không thể kết nối với máy chủ. Vui lòng thử lại.'
}

export function useAdminQuery(path, query = '') {
  const url = query ? path + '?' + query : path
  const token = useAccessToken()
  const [attempt, setAttempt] = useState(0)
  const [response, setResponse] = useState(null)

  useEffect(() => {
    if (!url || !token) return
    const controller = new AbortController()
    apiClient.get(url, { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted && token === getAccessToken()) setResponse({ url, token, attempt, data })
      })
      .catch((error) => {
        if (!controller.signal.aborted && token === getAccessToken()) setResponse({ url, token, attempt, error })
      })
    return () => controller.abort()
  }, [url, token, attempt])

  const current = response?.url === url && response.token === token ? response : null
  const refreshing = Boolean(current?.data && current.attempt !== attempt)

  return {
    data: current?.data,
    error: current?.attempt === attempt ? current.error : undefined,
    refreshing,
    reload: () => setAttempt((value) => value + 1),
    replaceData: (data) => {
      if (token === getAccessToken()) setResponse({ url, token, attempt, data })
    },
  }
}

export async function updateAdminOrderStatus(orderId, expectedOrderStatus, orderStatus) {
  const { data } = await apiClient.patch('/admin/orders/' + orderId + '/status', { expectedOrderStatus, orderStatus })
  return data
}
