import { useEffect, useState } from 'react'
import { apiClient, getAccessToken } from '../api/client'

const changed = 'mach:loyalty-changed'

async function loyaltyRequest(path, signal, method = 'get') {
  const { data } = await apiClient.request({ url: '/loyalty' + path, method, signal })
  return data
}

export const fetchLoyaltyWheel = (signal) => loyaltyRequest('/wheel', signal)
export const spinLoyaltyWheel = (signal) => loyaltyRequest('/wheel/spin', signal, 'post')
export const loyaltyError = (error, fallback) => error.response?.data?.detail || fallback

export function refreshLoyalty() {
  window.dispatchEvent(new Event(changed))
}

export function useLoyaltyProfile(token) {
  const [snapshot, setSnapshot] = useState(null)
  const [revision, setRevision] = useState(0)
  const profile = snapshot?.token === token && snapshot.revision === revision ? snapshot : null

  useEffect(() => {
    const refresh = () => setRevision((value) => value + 1)
    window.addEventListener(changed, refresh)
    return () => window.removeEventListener(changed, refresh)
  }, [])

  useEffect(() => {
    if (!token) return
    const controller = new AbortController()
    const current = () => !controller.signal.aborted && getAccessToken() === token
    loyaltyRequest('/me', controller.signal).then((data) => {
      if (current()) setSnapshot({ token, revision, data })
    }).catch((error) => {
      if (current()) setSnapshot({ token, revision, error: error.response?.status === 403
        ? '' : loyaltyError(error, 'Không thể tải quyền lợi và ví voucher.') })
    })
    return () => controller.abort()
  }, [token, revision])

  return { data: profile?.data, error: profile?.error, loading: Boolean(token && !profile), retry: refreshLoyalty }
}
