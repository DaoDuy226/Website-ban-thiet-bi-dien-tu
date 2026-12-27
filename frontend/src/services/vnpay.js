import { apiClient } from '../api/client'

export const vnpayEnabled = import.meta.env.VITE_VNPAY_ENABLED === 'true'

export function validOrderId(orderId) {
  return /^[1-9]\d*$/.test(String(orderId)) && Number(orderId) <= 2147483647
}

export const vnpayResultPath = (orderId) => '/orders/' + orderId + '/payment-result'

export function vnpayGatewayUrl(value) {
  if (!value) return null
  try {
    const url = new URL(value)
    if (url.origin === 'https://sandbox.vnpayment.vn' && url.pathname === '/paymentv2/vpcpay.html' && !url.username && !url.password) {
      return url.href
    }
  } catch {
    // An invalid URL should not be offered as a payment action.
  }
  return null
}

function replayStorageKey(order) {
  return 'mach_vnpay_replay:' + order.orderNumber
}

export function rememberVnpayOrder(order, key) {
  try {
    sessionStorage.setItem(replayStorageKey(order), key)
  } catch {
    // The order is still accessible from the customer's order history.
  }
}

export function vnpayReplayKey(order) {
  try {
    return sessionStorage.getItem(replayStorageKey(order))
  } catch {
    return null
  }
}

export function forgetVnpayOrder(order) {
  try {
    sessionStorage.removeItem(replayStorageKey(order))
  } catch {
    // Ignore storage cleanup failures.
  }
}

export async function retryExpiredVnpayOrder(order, key) {
  const { data } = await apiClient.post('/orders', {
    paymentMethod: 'vnpay',
    shippingAddress: order.shippingAddress,
    note: order.note,
    items: order.items.map(({ variantId, quantity }) => ({ variantId, quantity })),
  }, { headers: { 'Idempotency-Key': key } })
  return data
}
