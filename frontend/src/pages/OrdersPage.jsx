import { useEffect, useState } from 'react'
import { Check, ChevronLeft, ChevronRight, RefreshCw } from 'lucide-react'
import { Link, Navigate, useParams } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals, PaymentStatus } from '../components/OrderUI'
import { formatMoney, formatOrderDate, getLatestPayment, getPaymentStatus } from '../data/orders'
import { fetchOrderDetail, fetchOrderHistory } from '../services/orderService'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

function paymentLabel(order) {
  const method = order.paymentMethod === 'vnpay' ? 'VNPay' : 'COD'
  return `${method} · ${order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Chưa thanh toán'}`
}

function DataSourceBanner({ onRetry, reason, source }) {
  if (source === 'api') return null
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
            <RefreshCw size={13} /> Thử tải lại
          </button>
        )}
      </div>
    )
  }
  return null
}

export function OrderHistoryPage() {
  const [page, setPage] = useState(1)
  const [reloadTick, setReloadTick] = useState(0)
  const [state, setState] = useState({
    loading: true,
    source: 'api',
    reason: null,
    errorMessage: '',
    items: [],
    totalPages: 1,
    totalCount: 0,
  })

  useEffect(() => {
    const controller = new AbortController()
    fetchOrderHistory({ page, pageSize: 10, signal: controller.signal })
      .then((res) => {
        if (controller.signal.aborted) return
        setState({
          loading: false,
          source: res.source,
          reason: res.reason,
          errorMessage: res.errorMessage || '',
          items: res.items,
          totalPages: res.totalPages,
          totalCount: res.totalCount,
        })
      })
      .catch(() => {
        if (controller.signal.aborted) return
        setState((prev) => ({
          ...prev,
          loading: false,
          errorMessage: 'Không thể tải lịch sử đơn hàng.',
        }))
      })

    return () => controller.abort()
  }, [page, reloadTick])

  const subtitle =
    state.source === 'api'
      ? `Danh sách đơn hàng đồng bộ từ máy chủ (${state.totalCount} đơn).`
      : 'Xem lại các đơn hàng đã đặt.'

  return (
    <OrderLayout title="Lịch sử đơn hàng" description={subtitle}>
      <DataSourceBanner
        onRetry={() => setReloadTick((prev) => prev + 1)}
        reason={state.reason}
        source={state.source}
      />

      {state.loading ? (
        <section className="order-card order-notice" role="status">
          <p className="mb-0">Đang tải lịch sử đơn hàng…</p>
        </section>
      ) : state.source === 'api-error' ? (
        <OrderNotice
          action={state.reason === 'unauthorized' ? 'Đăng nhập ngay' : 'Về trang chủ'}
          message={state.errorMessage}
          title="Không thể truy cập lịch sử đơn hàng"
          to={state.reason === 'unauthorized' ? '/login' : '/'}
        />
      ) : state.items.length === 0 ? (
        <OrderNotice
          action="Đi mua sắm"
          message="Đơn mới sẽ hiển thị tại đây sau khi bạn đặt hàng thành công."
          title="Bạn chưa có đơn hàng"
          to="/products"
        />
      ) : (
        <>
          <ul className="order-history">
            {state.items.map((order) => (
              <li className="order-card" key={order.orderId}>
                <div>
                  <h2>{order.orderNumber}</h2>
                  <time dateTime={order.createdAt}>{formatOrderDate(order.createdAt)}</time>
                </div>
                <div>
                  <OrderStatus status={order.orderStatus} />
                  <span>{paymentLabel(order)}</span>
                </div>
                <strong>{formatMoney(order.totalAmount)}</strong>
                <Link aria-label={`Xem chi tiết đơn ${order.orderNumber}`} to={`/orders/${order.orderId}`}>
                  Xem chi tiết <ChevronRight size={15} aria-hidden="true" />
                </Link>
              </li>
            ))}
          </ul>

          {state.source === 'api' && state.totalPages > 1 && (
            <nav aria-label="Phân trang lịch sử đơn hàng" className="order-pagination-bar">
              <button
                className="order-secondary"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                type="button"
              >
                <ChevronLeft size={15} /> Trang trước
              </button>
              <span>
                Trang {page} / {state.totalPages}
              </span>
              <button
                className="order-secondary"
                disabled={page >= state.totalPages}
                onClick={() => setPage((p) => Math.min(state.totalPages, p + 1))}
                type="button"
              >
                Trang sau <ChevronRight size={15} />
              </button>
            </nav>
          )}
        </>
      )}
    </OrderLayout>
  )
}

function OrderUnavailable({ message }) {
  return (
    <OrderLayout title="Không tìm thấy đơn hàng" trail={ordersTrail}>
      <OrderNotice
        action="Về lịch sử đơn hàng"
        message={message || 'Kiểm tra lại mã đơn hoặc chọn một đơn từ lịch sử đơn hàng.'}
        title="Không tìm thấy đơn hàng"
        to="/orders"
      />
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
            <Link
              aria-label={`Xem giao dịch ${payment.paymentId.toUpperCase()}`}
              to={`/orders/${order.orderId}/payments/${payment.paymentId}`}
            >
              Xem kết quả
            </Link>
          </li>
        ))}
      </ul>
    </section>
  )
}

function useOrderDetail(orderId) {
  const [reloadTick, setReloadTick] = useState(0)
  const [state, setState] = useState({
    loading: true,
    order: null,
    source: 'api',
    reason: null,
    errorMessage: '',
  })

  useEffect(() => {
    const controller = new AbortController()
    fetchOrderDetail(orderId, { signal: controller.signal })
      .then((res) => {
        if (controller.signal.aborted) return
        setState({
          loading: false,
          order: res.order,
          source: res.source,
          reason: res.reason,
          errorMessage: res.errorMessage || '',
        })
      })
      .catch(() => {
        if (controller.signal.aborted) return
        setState({
          loading: false,
          order: null,
          source: 'api-error',
          reason: 'error',
          errorMessage: 'Không thể tải chi tiết đơn hàng.',
        })
      })

    return () => controller.abort()
  }, [orderId, reloadTick])

  return { ...state, retry: () => setReloadTick((prev) => prev + 1) }
}

export function OrderConfirmationPage() {
  const { orderId } = useParams()
  const { errorMessage, loading, order, reason, retry, source } = useOrderDetail(orderId)

  if (loading) {
    return (
      <OrderLayout title="Xác nhận đơn hàng" trail={ordersTrail}>
        <section className="order-card order-notice" role="status">
          <p className="mb-0">Đang tải thông tin xác nhận đơn hàng…</p>
        </section>
      </OrderLayout>
    )
  }

  if (!order) return <OrderUnavailable message={errorMessage} />

  if (order.paymentMethod === 'vnpay') {
    const payment = getLatestPayment(order)
    return payment
      ? <Navigate to={`/orders/${orderId}/payments/${payment.paymentId}`} replace />
      : <OrderUnavailable />
  }

  return (
    <OrderLayout title="Xác nhận đơn hàng" trail={ordersTrail}>
      <DataSourceBanner onRetry={retry} reason={reason} source={source} />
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
  const { errorMessage, loading, order, reason, retry, source } = useOrderDetail(orderId)

  if (loading) {
    return (
      <OrderLayout title="Chi tiết đơn hàng" trail={ordersTrail}>
        <section className="order-card order-notice" role="status">
          <p className="mb-0">Đang tải chi tiết đơn hàng…</p>
        </section>
      </OrderLayout>
    )
  }

  if (!order) return <OrderUnavailable message={errorMessage} />

  const { recipientName, phone, addressLine } = order.shippingAddress
  const payment = getLatestPayment(order)
  return (
    <OrderLayout title={`Đơn hàng ${order.orderNumber}`} trail={ordersTrail}>
      <DataSourceBanner onRetry={retry} reason={reason} source={source} />
      <p className="order-intro">
        Ngày đặt <time dateTime={order.createdAt}>{formatOrderDate(order.createdAt)}</time>
        {source === 'api' && ' · Đồng bộ trực tiếp từ máy chủ'}
      </p>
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
          <OrderTotals
            amounts={order}
            label={order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Cần thanh toán'}
          />
          <div className="order-action-row">
            {payment && (
              <Link className="button-primary" to={`/orders/${orderId}/payments/${payment.paymentId}`}>
                Xem kết quả VNPay
              </Link>
            )}
            <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
          </div>
        </aside>
      </div>
    </OrderLayout>
  )
}
