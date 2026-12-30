import { useCallback, useEffect, useRef, useState } from 'react'
import { toast } from 'react-toastify'
import { apiClient, clearAccessToken, getAccessToken, useAccessToken } from '../api/client'

export function useStoreCart(navigate) {
  const token = useAccessToken()
  const [snapshot, setSnapshot] = useState(null)
  const [failure, setFailure] = useState(null)
  const [pendingToken, setPendingToken] = useState(null)
  const [sessionToken, setSessionToken] = useState(token)
  if (sessionToken !== token) {
    setSessionToken(token)
    setSnapshot(null)
    setFailure(null)
  }
  const pending = Boolean(token && pendingToken === token)
  const queue = useRef(Promise.resolve())
  const items = snapshot?.token === token ? snapshot.items : []

  function update(data, accessToken) {
    if (accessToken !== getAccessToken()) return
    setSnapshot({
      token: accessToken,
      version: data.cartVersion,
      items: data.items.map((item) => ({
        id: item.itemId,
        variantId: item.variantId,
        name: item.productName,
        variant: item.variantName,
        image: item.imageUrl,
        price: item.unitPrice,
        stock: item.availableQuantity,
        quantity: item.quantity,
      })),
    })
    setFailure(null)
  }

  const showError = useCallback((error, accessToken, notify = false) => {
    if (accessToken !== getAccessToken()) return
    if (error.response?.status === 401) {
      clearAccessToken()
      if (notify) {
        toast.info('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.', { toastId: 'session-expired' })
        navigate('/login', { replace: true })
      }
      return
    }
    const message =
      error.response?.data?.detail ||
      error.response?.data?.message ||
      (error.response?.status === 403 ? 'Giỏ hàng chỉ dành cho tài khoản khách hàng.' : 'Không thể cập nhật giỏ hàng. Vui lòng thử lại.')
    setFailure({ token: accessToken, message })
    if (notify) {
      toast.error(message, { toastId: 'cart-api-error' })
    }
  }, [navigate])

  function run(request, { notifyError = true, reconcile = true } = {}) {
    if (!token) {
      navigate('/login')
      return Promise.resolve(false)
    }
    setPendingToken(token)
    const operation = queue.current.then(async () => {
      if (token !== getAccessToken()) return false
      try {
        const { data } = await request()
        if (token !== getAccessToken()) return false
        update(data, token)
        return true
      } catch (error) {
        if (reconcile && token === getAccessToken() && [404, 409].includes(error.response?.status)) {
          try {
            const { data } = await apiClient.get('/cart')
            if (token === getAccessToken()) {
              update(data, token)
              if (notifyError) {
                toast.info(error.response?.data?.detail || 'Giỏ hàng đã được tải lại. Hãy kiểm tra số lượng trước khi tiếp tục.', { toastId: 'cart-api-error' })
              }
            }
            return false
          } catch (reloadError) {
            showError(reloadError, token, notifyError)
            return false
          }
        }
        showError(error, token, notifyError)
        return false
      }
    })
    queue.current = operation
    void operation.finally(() => {
      if (queue.current === operation) setPendingToken(null)
    })
    return operation
  }

  useEffect(() => {
    if (!token) return
    const controller = new AbortController()
    const initialQueue = queue.current
    apiClient.get('/cart', { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted && queue.current === initialQueue) update(data, token)
      })
      .catch((error) => {
        if (!controller.signal.aborted && queue.current === initialQueue) showError(error, token, false)
      })
    return () => controller.abort()
  }, [token, showError])

  return {
    cartItems: items,
    cartVersion: snapshot?.token === token ? snapshot?.version : undefined,
    cartCount: items.reduce((count, item) => count + item.quantity, 0),
    cartLoading: Boolean(token && snapshot?.token !== token && failure?.token !== token),
    cartBusy: pending,
    cartError: failure?.token === token ? failure.message : '',
    refreshCart: () => run(() => apiClient.get('/cart'), { notifyError: false, reconcile: false }),
    addVariant: (variantId, quantity = 1) =>
      run(() => apiClient.post('/cart/items', { variantId, quantity })),
    changeQuantity: (id, delta) => {
      const item = items.find((entry) => entry.id === id)
      if (!item || pending) return
      return run(() => apiClient.patch(`/cart/items/${id}`, { quantity: item.quantity + delta }))
    },
    removeFromCart: (id) => run(() => apiClient.delete(`/cart/items/${id}`)),
    clearCart: () => {
      if (token && token === getAccessToken()) setSnapshot({ token, items: [] })
    },
  }
}
