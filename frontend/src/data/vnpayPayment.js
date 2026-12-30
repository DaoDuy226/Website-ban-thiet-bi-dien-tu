const sandboxGateway = 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html'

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
    isSandbox: acceptedGateway?.origin === new URL(sandboxGateway).origin,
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
