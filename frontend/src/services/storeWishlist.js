import { useCallback, useEffect, useRef, useState } from 'react'
import { toast } from 'react-toastify'
import { apiClient, clearAccessToken, getAccessToken } from '../api/client'

const empty = []

async function readWishlist(signal) {
  const { data } = await apiClient.get('/wishlist', { signal })
  return data.map((item) => ({ ...item, id: item.productId, savedPrice: item.minPrice, savedAt: item.addedAt }))
}

export function useStoreWishlist(navigate) {
  const token = getAccessToken()
  const [snapshot, setSnapshot] = useState(null)
  const [retry, setRetry] = useState(0)
  const [busy, setBusy] = useState(false)
  const writing = useRef(false)
  const revision = useRef(0)
  const current = snapshot?.token === token && snapshot.retry === retry ? snapshot : null
  const entries = current?.entries ?? empty
  const handleExpiry = useCallback((error, requestToken) => {
    if (error.response?.status !== 401 || getAccessToken() !== requestToken) return false
    clearAccessToken()
    setSnapshot(null)
    navigate('/login', { replace: true })
    return true
  }, [navigate])

  useEffect(() => {
    if (!token) return
    const controller = new AbortController()
    const version = revision.current
    apiClient.get('/auth/me', { signal: controller.signal })
      .then(async ({ data }) => {
        if (!Array.isArray(data.roles) || !data.roles.includes('Customer')) return { forbidden: true }
        return { entries: await readWishlist(controller.signal) }
      })
      .then((result) => {
        if (!controller.signal.aborted && revision.current === version && getAccessToken() === token) setSnapshot({ token, retry, ...result })
      })
      .catch((error) => {
        if (controller.signal.aborted || revision.current !== version || getAccessToken() !== token) return
        if (!handleExpiry(error, token)) setSnapshot({ token, retry, failed: true })
      })
    return () => controller.abort()
  }, [token, retry, handleExpiry])

  async function mutate(operation) {
    if (!token) {
      navigate('/login')
      return false
    }
    if (writing.current || !current) return false
    if (current.forbidden) {
      toast.info('Danh sách yêu thích dành cho tài khoản khách hàng.')
      return false
    }
    if (current.failed) {
      toast.error('Không thể tải danh sách yêu thích. Vui lòng tải lại danh sách.')
      return false
    }
    writing.current = true
    revision.current += 1
    setBusy(true)
    try {
      await operation()
      if (getAccessToken() !== token) return false
      const items = await readWishlist()
      if (getAccessToken() !== token) return false
      setSnapshot({ token, retry, entries: items })
      return true
    } catch (error) {
      if (getAccessToken() !== token || handleExpiry(error, token)) return false
      toast.error(error.response?.data?.detail || 'Không thể cập nhật danh sách yêu thích.')
      setRetry((count) => count + 1)
      return false
    } finally {
      writing.current = false
      setBusy(false)
    }
  }
  const remove = (id) => apiClient.delete(`/wishlist/${id}`)
  return {
    entries, busy, signedIn: Boolean(token), loading: Boolean(token && !current), failed: Boolean(current?.failed), forbidden: Boolean(current?.forbidden),
    reload: () => setRetry((count) => count + 1),
    toggle: (id) => mutate(() => entries.some((item) => item.id === id) ? remove(id) : apiClient.post('/wishlist', { productId: id })),
    remove: (id) => mutate(() => remove(id)),
    clear: () => mutate(async () => {
      for (const { id } of entries) {
        if (getAccessToken() !== token) return
        await remove(id)
      }
    }),
  }
}
