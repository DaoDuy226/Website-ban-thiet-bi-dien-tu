import { useEffect, useState } from 'react'
import { apiClient, getAccessToken } from '../api/client'

export function useOrderRequest(path, attempt = 0) {
  const [response, setResponse] = useState(null)
  const token = getAccessToken()
  useEffect(() => {
    if (!path || !token) return
    const controller = new AbortController()
    apiClient.get(path, { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted) setResponse({ path, token, attempt, data })
      })
      .catch((error) => {
        if (!controller.signal.aborted) setResponse({ path, token, attempt, status: error.response?.status ?? 0 })
      })
    return () => controller.abort()
  }, [path, token, attempt])
  if (!token) return { status: 401 }
  return response?.path === path && response.token === token && response.attempt === attempt ? response : null
}
