const sandboxGateway = 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html'
const sandboxHosts = ['sandbox.vnpayment.vn', 'sandbox.vnpaytest.vn']

function parseHttpsUrl(value) {
  try {
    const url = new URL(value)
    return url.protocol === 'https:' && !url.username && !url.password && !url.hash ? url : null
  } catch {
    return null
  }
}

export function vnpayGatewaySettings(configuredUrl) {
  const gateway = parseHttpsUrl(configuredUrl?.trim() || sandboxGateway)
  const acceptedGateway = gateway && !gateway.search ? gateway : null
  return {
    isSandbox: sandboxHosts.includes(acceptedGateway?.host),
    enabled: Boolean(acceptedGateway),
    paymentUrl(value) {
      const url = parseHttpsUrl(value)
      return url && acceptedGateway && url.origin === acceptedGateway.origin && url.pathname === acceptedGateway.pathname
        ? url.href
        : null
    },
  }
}

export const vnpayGateway = vnpayGatewaySettings(import.meta.env?.VITE_VNPAY_GATEWAY_URL)
export const vnpayLabel = vnpayGateway.isSandbox ? 'VNPay Sandbox' : 'VNPay'

export function vnpayPaymentView(order, now) {
  const deadline = Date.parse(order.paymentExpiresAt)
  const hasDeadline = Number.isFinite(deadline)
  const expired = hasDeadline && now >= deadline
  const paid = order.paymentStatus === 'paid'
  const cancelled = order.orderStatus === 'cancelled'
  const payable = order.paymentStatus === 'unpaid' && order.orderStatus === 'pending_payment'

  let status = 'waiting'
  if (paid && cancelled) status = 'latePayment'
  else if (paid) status = 'paid'
  else if (cancelled) status = 'cancelled'
  else if (expired) status = 'expired'

  return { status, canPay: payable && hasDeadline && !expired, payable }
}

export function shouldPollVnpay(order) {
  return order?.paymentMethod === 'vnpay' && order.orderStatus === 'pending_payment' && order.paymentStatus !== 'paid'
}

export function buildVnpayRetryPayload(order) {
  return {
    cartVersion: 'retry',
    paymentMethod: 'vnpay',
    shippingAddress: order.shippingAddress,
    note: order.note ?? null,
    items: order.items.map(({ variantId, quantity }) => ({ variantId, quantity })),
    couponCode: order.couponCode ?? null,
    ...(order.walletClaimId ? { walletClaimId: order.walletClaimId } : {}),
    expectedTotalAmount: order.totalAmount,
  }
}

export function vnpayRequestMessage(status, code, stage) {
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.'
  if (status === 403) return 'Tài khoản này không có quyền thực hiện thao tác.'
  if (status === 404) return 'Không tìm thấy đơn thanh toán.'
  if (code === 'ORDER_NOT_PAYABLE') return 'Đơn này không còn có thể thanh toán.'
  if (code === 'PAYMENT_RETRY_UNAVAILABLE') return 'Không thể mở thêm phiên thanh toán cho đơn này.'
  if (code === 'PAYMENT_ATTEMPT_ACTIVE') return 'Đơn vẫn còn phiên thanh toán. Hãy tải lại để kiểm tra.'
  if (!status || status >= 500) return 'Chưa kết nối được dịch vụ thanh toán. Vui lòng thử lại.'
  return stage === 'return'
    ? 'Máy chủ chưa xác thực được kết quả trả về từ VNPay.'
    : 'Chưa thể mở phiên VNPay mới. Hãy kiểm tra trạng thái đơn và thử lại.'
}
