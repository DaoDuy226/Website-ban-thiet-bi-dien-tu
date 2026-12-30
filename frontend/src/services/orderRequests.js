import { useEffect, useState } from 'react'
import { apiClient, getAccessToken, useAccessToken } from '../api/client'

const pollInterval = 5000
const pollWindow = 60000

export function useOrderRequest(path, attempt = 0, { pollWhen, keepPrevious = false } = {}) {
  const [response, setResponse] = useState(null)
  const token = useAccessToken()
  useEffect(() => {
    if (!path || !token) return
    const controller = new AbortController()
    const started = Date.now()
    let timer
    let latest = null

    function currentSession() {
      return !controller.signal.aborted && getAccessToken() === token
    }

    async function load() {
      try {
        const { data } = await apiClient.get(path, { signal: controller.signal, timeout: 10000 })
        if (!currentSession()) return
        latest = data
        setResponse({ path, token, attempt, data })
      } catch (error) {
        if (!currentSession()) return
        const status = error.response?.status ?? 0
        if (latest && (!status || status >= 500)) {
          setResponse({ path, token, attempt, data: latest, pollError: true })
        } else {
          setResponse({ path, token, attempt, status })
          return
        }
      }
      if (pollWhen?.(latest) && Date.now() - started + pollInterval <= pollWindow) {
        timer = window.setTimeout(load, pollInterval)
      }
    }

    void load()
    return () => {
      controller.abort()
      window.clearTimeout(timer)
    }
  }, [path, token, attempt, pollWhen])
  if (!token) return { status: 401 }
  if (response?.path !== path || response.token !== token) return null
  if (response.attempt === attempt) return response
  return keepPrevious && response.data ? { ...response, refreshing: true } : null
}
