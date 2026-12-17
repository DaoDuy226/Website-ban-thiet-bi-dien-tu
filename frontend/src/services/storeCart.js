import { useCallback, useEffect, useRef, useState } from 'react'
import { apiClient, clearAccessToken, getAccessToken } from '../api/client'

export function useStoreCart(navigate) {
  const token = getAccessToken()
  const [snapshot, setSnapshot] = useState(null)
  const [failure, setFailure] = useState(null)
  const [pending, setPending] = useState(false)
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

  const showError = useCallback((error, accessToken) => {
    if (accessToken !== getAccessToken()) return
    if (error.response?.status === 401) {
      clearAccessToken()
      navigate('/login', { replace: true })
      return
    }
    setFailure({ token: accessToken, message: error.response?.data?.detail || 'Không thể cập nhật giỏ hàng. Vui lòng thử lại.' })
  }, [navigate])

  function run(request) {
    if (!token) {
      navigate('/login')
      return Promise.resolve(false)
    }
    setPending(true)
    const operation = queue.current.then(async () => {
      if (token !== getAccessToken()) return false
      try {
        const { data } = await request()
        update(data, token)
        return true
      } catch (error) {
        showError(error, token)
        return false
      }
    })
    queue.current = operation
    void operation.finally(() => {
      if (queue.current === operation) setPending(false)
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
        if (!controller.signal.aborted && queue.current === initialQueue) showError(error, token)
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
    refreshCart: () => run(() => apiClient.get('/cart')),
    addVariant: (variantId) => run(() => apiClient.post('/cart/items', { variantId, quantity: 1 })),
    changeQuantity: (id, delta) => {
      const item = items.find((entry) => entry.id === id)
      if (!item || pending) return
      return run(() => apiClient.patch(`/cart/items/${id}`, { quantity: item.quantity + delta }))
    },
    removeFromCart: (id) => run(() => apiClient.delete(`/cart/items/${id}`)),
    clearCart: () => setSnapshot({ token, items: [] }),
  }
}
