import { useCallback, useEffect, useRef, useState } from 'react'
import { toast } from 'react-toastify'
import { apiClient, clearAccessToken, getAccessToken, useAccessToken } from '../api/client'

const empty = []

async function readWishlist(signal) {
  const { data } = await apiClient.get('/wishlist', { signal })
  return data.map((item) => ({ ...item, id: item.productId, savedPrice: item.minPrice, savedAt: item.addedAt }))
}

export function useStoreWishlist(navigate) {
  const token = useAccessToken()
  const [snapshot, setSnapshot] = useState(null)
  const [retry, setRetry] = useState(0)
  const [busyToken, setBusyToken] = useState(null)
  const [sessionToken, setSessionToken] = useState(token)
  if (sessionToken !== token) {
    setSessionToken(token)
    setSnapshot(null)
  }
  const writing = useRef(null)
  const revision = useRef(0)
  const verifiedRole = useRef(null)
  const current = snapshot?.token === token && snapshot.retry === retry ? snapshot : null
  const entries = current?.entries ?? empty
  const handleExpiry = useCallback((error, requestToken, interactive = false) => {
    if (error.response?.status !== 401 || getAccessToken() !== requestToken) return false
    clearAccessToken()
    verifiedRole.current = null
    setSnapshot(null)
    if (interactive) {
      toast.info('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.', { toastId: 'session-expired' })
      navigate('/login', { replace: true })
    }
    return true
  }, [navigate])

  useEffect(() => {
    if (verifiedRole.current?.token !== token) verifiedRole.current = null
    if (!token) return
    const controller = new AbortController()
    const version = revision.current
    async function load() {
      let role = verifiedRole.current
      if (!role) {
        const { data } = await apiClient.get('/auth/me', { signal: controller.signal })
        if (controller.signal.aborted || getAccessToken() !== token) return
        const roles = data?.roles
        if (!Array.isArray(roles)) return { forbidden: true }
        role = { token, roles }
        verifiedRole.current = role
      }
      if (!role.roles.includes('Customer')) return { forbidden: true, roles: role.roles }
      return { entries: await readWishlist(controller.signal), roles: role.roles }
    }
    load()
      .then((result) => {
        if (!controller.signal.aborted && revision.current === version && getAccessToken() === token) setSnapshot({ token, retry, ...result })
      })
      .catch((error) => {
        if (controller.signal.aborted || revision.current !== version || getAccessToken() !== token) return
        if (!handleExpiry(error, token)) setSnapshot({ token, retry, failed: true, roles: verifiedRole.current?.roles })
      })
    return () => controller.abort()
  }, [token, retry, handleExpiry])

  async function mutate(operation) {
    if (!token) {
      navigate('/login')
      return false
    }
    if (writing.current?.token === token || getAccessToken() !== token || !current) return false
    if (current.forbidden) {
      toast.info('Danh sách yêu thích dành cho tài khoản khách hàng.')
      return false
    }
    if (current.failed) {
      toast.error('Không thể tải danh sách yêu thích. Vui lòng tải lại danh sách.')
      return false
    }
    const operationOwner = { token }
    writing.current = operationOwner
    revision.current += 1
    setBusyToken(token)
    try {
      await operation()
      if (getAccessToken() !== token) return false
      const items = await readWishlist()
      if (getAccessToken() !== token) return false
      setSnapshot({ token, retry, entries: items, roles: current.roles })
      return true
    } catch (error) {
      if (getAccessToken() !== token || handleExpiry(error, token, true)) return false
      toast.error(error.response?.data?.detail || 'Không thể cập nhật danh sách yêu thích.')
      setRetry((count) => count + 1)
      return false
    } finally {
      if (writing.current === operationOwner) {
        writing.current = null
        setBusyToken(null)
      }
    }
  }
  const remove = (id) => apiClient.delete(`/wishlist/${id}`)
  return {
    entries, busy: Boolean(token && busyToken === token), signedIn: Boolean(token), loading: Boolean(token && !current), failed: Boolean(current?.failed), forbidden: Boolean(current?.forbidden),
    roles: current?.roles ?? empty,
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
