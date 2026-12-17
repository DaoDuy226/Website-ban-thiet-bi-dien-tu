import { apiClient, getAccessToken } from '../api/client'
import { readOrder, readOrders } from '../data/orders'

function toSnakeStatus(value, fallback) {
  if (!value) return fallback
  return String(value)
    .replace(/([a-z0-9])([A-Z])/g, '$1_$2')
    .replace(/[\s-]+/g, '_')
    .toLowerCase()
}

function normalizeOrderItem(item) {
  const unitPrice = Number(item.unitPrice ?? item.price ?? 0)
  const quantity = Number(item.quantity ?? 1)
  return {
    productId: item.productId,
    variantId: item.variantId,
    productName: item.productName ?? item.name ?? 'Sản phẩm',
    variantName: item.variantName ?? item.variant ?? '',
    imageUrl: item.imageUrl ?? item.image ?? null,
    unitPrice,
    quantity,
    lineTotal: Number(item.lineTotal ?? unitPrice * quantity),
  }
}

function normalizePayment(payment) {
  return {
    paymentId: String(payment.paymentId ?? payment.id ?? ''),
    provider: String(payment.provider ?? 'vnpay').toLowerCase(),
    status: toSnakeStatus(payment.status, 'pending'),
    amount: Number(payment.amount ?? 0),
    txnRef: payment.txnRef ?? '',
    paymentUrl: payment.paymentUrl ?? null,
    createdAt: payment.createdAt ?? null,
    expiresAt: payment.expiresAt ?? null,
    paidAt: payment.paidAt ?? null,
  }
}

export function normalizeOrderRecord(raw) {
  if (!raw) return null
  const shipping = raw.shippingAddress ?? {
    recipientName: raw.recipientName ?? '',
    phone: raw.phone ?? '',
    addressLine: raw.addressLine ?? '',
  }
  const items = Array.isArray(raw.items) ? raw.items.map(normalizeOrderItem) : []
  const payments = Array.isArray(raw.payments) ? raw.payments.map(normalizePayment) : []
  const subtotal = Number(raw.subtotal ?? items.reduce((sum, item) => sum + item.lineTotal, 0))
  const discountAmount = Number(raw.discountAmount ?? 0)
  const shippingFee = Number(raw.shippingFee ?? 0)

  return {
    orderId: String(raw.orderId ?? raw.id ?? ''),
    orderNumber: raw.orderNumber ?? `DH${String(raw.orderId ?? raw.id ?? '').padStart(6, '0')}`,
    createdAt: raw.createdAt ?? new Date().toISOString(),
    orderStatus: toSnakeStatus(raw.orderStatus, 'pending_confirmation'),
    paymentMethod: toSnakeStatus(raw.paymentMethod, 'cod'),
    paymentStatus: toSnakeStatus(raw.paymentStatus, 'unpaid'),
    shippingAddress: {
      recipientName: shipping.recipientName ?? '',
      phone: shipping.phone ?? '',
      addressLine: shipping.addressLine ?? '',
    },
    note: raw.note ?? '',
    couponCode: raw.couponCode ?? null,
    items,
    itemCount: Number(raw.itemCount ?? items.length),
    payments,
    subtotal,
    discountAmount,
    shippingFee,
    totalAmount: Number(raw.totalAmount ?? subtotal - discountAmount + shippingFee),
    currency: raw.currency ?? 'VND',
  }
}

export async function fetchOrderHistory({ page = 1, pageSize = 10, signal } = {}) {
  if (!getAccessToken()) {
    const localOrders = readOrders()
    return {
      source: 'local',
      reason: 'unauthenticated',
      page: 1,
      pageSize: localOrders.length || pageSize,
      totalCount: localOrders.length,
      totalPages: 1,
      items: localOrders,
    }
  }

  try {
    const { data } = await apiClient.get('/orders', {
      params: { page, pageSize },
      signal,
    })
    const rawItems = Array.isArray(data) ? data : data?.items ?? []
    return {
      source: 'api',
      reason: null,
      page: Number(data?.page ?? page),
      pageSize: Number(data?.pageSize ?? pageSize),
      totalCount: Number(data?.totalCount ?? rawItems.length),
      totalPages: Math.max(1, Number(data?.totalPages ?? 1)),
      items: rawItems.map(normalizeOrderRecord).filter(Boolean),
    }
  } catch (error) {
    if (error.name === 'CanceledError' || error.code === 'ERR_CANCELED') throw error
    const status = error.response?.status
    if (status === 401 || status === 403) {
      return {
        source: 'api-error',
        reason: status === 401 ? 'unauthorized' : 'forbidden',
        errorMessage:
          error.response?.data?.message ||
          (status === 401
            ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
            : 'Tài khoản hiện tại không có quyền xem đơn hàng khách.'),
        page: 1,
        pageSize,
        totalCount: 0,
        totalPages: 1,
        items: [],
      }
    }

    const localOrders = readOrders()
    return {
      source: 'local',
      reason: 'offline',
      page: 1,
      pageSize: localOrders.length || pageSize,
      totalCount: localOrders.length,
      totalPages: 1,
      items: localOrders,
    }
  }
}

export async function fetchOrderDetail(orderId, { signal } = {}) {
  const numericId = /^\d+$/.test(String(orderId))
  if (getAccessToken() && numericId) {
    try {
      const { data } = await apiClient.get(`/orders/${encodeURIComponent(orderId)}`, { signal })
      return {
        source: 'api',
        order: normalizeOrderRecord(data),
        reason: null,
      }
    } catch (error) {
      if (error.name === 'CanceledError' || error.code === 'ERR_CANCELED') throw error
      const status = error.response?.status
      if (status === 404) {
        const localFallback = readOrder(orderId)
        if (localFallback) {
          return { source: 'local', order: localFallback, reason: 'local-only' }
        }
        return { source: 'api', order: null, reason: 'not-found' }
      }
      if (status === 401 || status === 403) {
        return {
          source: 'api-error',
          order: null,
          reason: status === 401 ? 'unauthorized' : 'forbidden',
          errorMessage:
            error.response?.data?.message ||
            'Bạn cần đăng nhập đúng tài khoản để xem chi tiết đơn hàng này.',
        }
      }
    }
  }

  const localOrder = readOrder(orderId)
  return {
    source: 'local',
    order: localOrder,
    reason: getAccessToken() ? 'offline' : 'unauthenticated',
  }
}
