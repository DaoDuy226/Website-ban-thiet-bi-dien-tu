import { Check, ChevronRight, RefreshCw } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, Navigate, useParams, useSearchParams } from 'react-router-dom'
import { apiClient, getAccessToken } from '../api/client'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals, PaymentStatus } from '../components/OrderUI'
import { formatMoney, formatOrderDate, getLatestPayment, getPaymentStatus, readOrder, readOrders } from '../data/orders'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

function DataSourceBanner({ onRetry, reason }) {
  if (reason === 'unauthenticated') {
    return (
      <div className="order-source-banner" role="status">
        <span>
          Đang hiển thị đơn lưu cục bộ. <Link to="/login">Đăng nhập</Link> để đồng bộ đơn hàng từ máy chủ.
        </span>
      </div>
    )
  }
  if (reason === 'offline') {
    return (
      <div className="order-source-banner" role="status">
        <span>Chưa kết nối được API đơn hàng — đang hiển thị dữ liệu cục bộ trên trình duyệt.</span>
        {onRetry && (
          <button className="order-source-retry" onClick={onRetry} type="button">
            <RefreshCw size={13} aria-hidden="true" /> Thử tải lại
          </button>
        )}
      </div>
    )
  }
  return null
}

function useOrderRequest(path, reloadTick = 0) {
  const [response, setResponse] = useState(null)
  const token = getAccessToken()
  useEffect(() => {
    if (!path || !token) return
    const controller = new AbortController()
    apiClient.get(path, { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted) setResponse({ path, token, reloadTick, data })
      })
      .catch((error) => {
        if (!controller.signal.aborted) setResponse({ path, token, reloadTick, status: error.response?.status ?? 0 })
      })
    return () => controller.abort()
  }, [path, token, reloadTick])
  if (!token) return { status: 401 }
  return response?.path === path && response.token === token && response.reloadTick === reloadTick ? response : null
}

function OrderRequestNotice({ response, onRetry }) {
  if (response?.status === 404) return <OrderUnavailable />
  return (
    <OrderLayout title="Đơn hàng" trail={ordersTrail}>
      {!response ? <p role="status">Đang tải đơn hàng…</p> : response.status === 401 ? (
        <OrderNotice title="Đăng nhập để xem đơn hàng" message="Vui lòng đăng nhập vào tài khoản khách hàng." to="/login" action="Đăng nhập" />
      ) : (
        <div className="order-card order-notice">
          <p role="alert">{response.status === 403 ? 'Đơn hàng chỉ dành cho tài khoản khách hàng.' : 'Không thể tải đơn hàng. Vui lòng thử lại.'}</p>
          {response.status !== 403 && onRetry && (
            <button className="button-primary" onClick={onRetry} type="button">Thử tải lại</button>
          )}
        </div>
      )}
    </OrderLayout>
  )
}

function normalizeDetailOrder(order) {
  if (!order) return null
  return {
    ...order,
    items: (order.items ?? []).map((item) => ({ ...item, image: item.image ?? item.imageUrl })),
    payments: order.payments ?? [],
  }
}

function useOrderDetail(orderId) {
  const [reloadTick, setReloadTick] = useState(0)
  const apiOrder = /^\d+$/.test(orderId)
  const response = useOrderRequest(apiOrder ? `/orders/${orderId}` : null, reloadTick)
  const retry = () => setReloadTick((prev) => prev + 1)

  if (!apiOrder) {
    const localOrder = readOrder(orderId)
    return { order: localOrder, apiOrder: false, source: 'local', reason: getAccessToken() ? 'local-only' : 'unauthenticated', retry }
  }

  if (response?.data) {
    return { order: normalizeDetailOrder(response.data), response, apiOrder: true, source: 'api', reason: null, retry }
  }

  const canFallbackLocal = response?.status === 0 || (response?.status === 401 && !getAccessToken())
  if (canFallbackLocal) {
    const localOrder = readOrder(orderId)
    if (localOrder) {
      return {
        order: localOrder,
        response,
        apiOrder: false,
        source: 'local',
        reason: response?.status === 0 ? 'offline' : 'unauthenticated',
        retry,
      }
    }
  }

  return { order: null, response, apiOrder: true, source: 'api', reason: null, retry }
}

function paymentLabel(order) {
  const method = order.paymentMethod === 'vnpay' ? 'VNPay' : 'COD'
  return `${method} · ${order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Chưa thanh toán'}`
}

export function OrderHistoryPage() {
  const [searchParams] = useSearchParams()
  const [reloadTick, setReloadTick] = useState(0)
  const page = Math.max(1, Number.parseInt(searchParams.get('page'), 10) || 1)
  const response = useOrderRequest(`/orders?page=${page}`, reloadTick)
  const retry = () => setReloadTick((prev) => prev + 1)

  let orders = null
  let totalPages = 1
  let fallbackReason = null

  if (response?.data) {
    orders = response.data.items
    totalPages = response.data.totalPages
  } else {
    const canFallbackLocal = response?.status === 0 || (response?.status === 401 && !getAccessToken())
    if (canFallbackLocal) {
      const localOrders = readOrders()
      if (localOrders.length > 0) {
        orders = localOrders
        fallbackReason = response?.status === 0 ? 'offline' : 'unauthenticated'
      }
    }
  }

  if (!orders) return <OrderRequestNotice response={response} onRetry={retry} />

  return (
    <OrderLayout title="Lịch sử đơn hàng">
      {fallbackReason && <DataSourceBanner onRetry={retry} reason={fallbackReason} />}
      {orders.length === 0 ? (
        <OrderNotice title="Bạn chưa có đơn hàng" message="Đơn mới sẽ hiển thị tại đây sau khi bạn đặt hàng thành công." to="/" action="Đi mua sắm" />
      ) : (
        <ul className="order-history">
          {orders.map((order) => (
            <li className="order-card" key={order.orderId}>
              <div>
                <h2>{order.orderNumber}</h2>
                <time dateTime={order.createdAt}>{formatOrderDate(order.createdAt)}</time>
              </div>
              <div><OrderStatus status={order.orderStatus} /><span>{paymentLabel(order)}</span></div>
              <strong>{formatMoney(order.totalAmount)}</strong>
              <Link aria-label={`Xem chi tiết đơn ${order.orderNumber}`} to={`/orders/${order.orderId}`}>
                Xem chi tiết <ChevronRight size={15} aria-hidden="true" />
              </Link>
            </li>
          ))}
        </ul>
      )}
      {!fallbackReason && totalPages > 1 && (
        <nav className="order-actions" aria-label="Phân trang đơn hàng">
          {page > 1 && <Link className="order-secondary" to={`/orders?page=${page - 1}`}>Trang trước</Link>}
          {page < totalPages && <Link className="order-secondary" to={`/orders?page=${page + 1}`}>Trang sau</Link>}
        </nav>
      )}
    </OrderLayout>
  )
}

function OrderUnavailable() {
  return (
    <OrderLayout title="Không tìm thấy đơn hàng" trail={ordersTrail}>
      <OrderNotice title="Đơn hàng không khả dụng" message="Kiểm tra mã đơn hoặc chọn một đơn từ lịch sử." to="/orders" action="Về lịch sử đơn hàng" />
    </OrderLayout>
  )
}

function PaymentHistory({ order }) {
  return (
    <section className="order-card" aria-labelledby="payment-history-title">
      <h2 id="payment-history-title">Lịch sử giao dịch VNPay</h2>
      <ul className="payment-history">
        {[...order.payments].reverse().map((payment) => (
          <li key={payment.paymentId}>
            <div className="payment-history-entry">
              <strong>{payment.paymentId.toUpperCase()}</strong>
              {Number.isFinite(Date.parse(payment.createdAt)) && (
                <time dateTime={payment.createdAt}>{formatOrderDate(payment.createdAt)}</time>
              )}
            </div>
            <PaymentStatus status={getPaymentStatus(payment)} />
            <Link to={`/orders/${order.orderId}/payments/${payment.paymentId}`} aria-label={`Xem giao dịch ${payment.paymentId.toUpperCase()}`}>Xem kết quả</Link>
          </li>
        ))}
      </ul>
    </section>
  )
}

export function OrderConfirmationPage() {
  const { orderId } = useParams()
  const { order, response, apiOrder, reason, retry } = useOrderDetail(orderId)
  if (!order) return apiOrder ? <OrderRequestNotice response={response} onRetry={retry} /> : <OrderUnavailable />
  if (order.paymentMethod === 'vnpay') {
    const payment = getLatestPayment(order)
    return payment
      ? <Navigate to={`/orders/${orderId}/payments/${payment.paymentId}`} replace />
      : <OrderUnavailable />
  }

  return (
    <OrderLayout title="Xác nhận đơn hàng" trail={ordersTrail}>
      {reason && <DataSourceBanner onRetry={retry} reason={reason} />}
      <section className="order-card order-notice order-confirmation">
        <span className="order-notice-icon order-success"><Check size={32} aria-hidden="true" /></span>
        <h2>Đặt hàng thành công</h2>
        <p>Đơn COD đang chờ xác nhận. Bạn sẽ thanh toán khi nhận hàng.</p>
        <div className="order-confirmation-code">
          <div><span>Mã đơn</span><strong>{order.orderNumber}</strong></div>
          <strong>{formatMoney(order.totalAmount)}</strong>
        </div>
        <OrderStatus status={order.orderStatus} />
        <div className="order-actions">
          <Link className="button-primary" to={`/orders/${order.orderId}`}>Xem chi tiết đơn</Link>
          <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
        </div>
      </section>
    </OrderLayout>
  )
}

export function OrderDetailPage() {
  const { orderId } = useParams()
  const { order, response, apiOrder, reason, retry } = useOrderDetail(orderId)
  if (!order) return apiOrder ? <OrderRequestNotice response={response} onRetry={retry} /> : <OrderUnavailable />

  const { recipientName, phone, addressLine } = order.shippingAddress
  const payment = getLatestPayment(order)
  return (
    <OrderLayout title={`Đơn hàng ${order.orderNumber}`} trail={ordersTrail}>
      {reason && <DataSourceBanner onRetry={retry} reason={reason} />}
      <p className="order-intro">Ngày đặt <time dateTime={order.createdAt}>{formatOrderDate(order.createdAt)}</time></p>
      <div className="order-grid">
        <div className="order-stack">
          <section className="order-card">
            <h2>Sản phẩm đã đặt</h2>
            <OrderLines items={order.items} showUnitPrice />
          </section>
          <section className="order-card">
            <h2>Thông tin giao hàng</h2>
            <dl className="order-address">
              <div><dt>Người nhận</dt><dd>{recipientName}</dd></div>
              <div><dt>Số điện thoại</dt><dd>{phone}</dd></div>
              <div><dt>Địa chỉ</dt><dd>{addressLine}</dd></div>
              {order.note && <div><dt>Ghi chú</dt><dd>{order.note}</dd></div>}
            </dl>
          </section>
          {payment && <PaymentHistory order={order} />}
        </div>
        <aside className="order-card order-summary" aria-labelledby="order-summary-title">
          <h2 id="order-summary-title">Thông tin đơn hàng</h2>
          <dl className="order-address">
            <div><dt>Trạng thái đơn</dt><dd><OrderStatus status={order.orderStatus} /></dd></div>
            <div><dt>Thanh toán</dt><dd>{paymentLabel(order)}</dd></div>
          </dl>
          <OrderTotals amounts={order} label={order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Cần thanh toán'} />
          <div className="order-action-row">
            {payment && (
              <Link className="button-primary" to={`/orders/${orderId}/payments/${payment.paymentId}`}>Xem kết quả VNPay</Link>
            )}
            <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
          </div>
        </aside>
      </div>
    </OrderLayout>
  )
}
