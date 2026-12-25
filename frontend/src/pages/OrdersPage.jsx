import { Check, ChevronRight } from 'lucide-react'
import { useState } from 'react'
import { Link, Navigate, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals } from '../components/OrderUI'
import { formatMoney, formatOrderDate } from '../data/orders'
import { useOrderRequest } from '../services/orderRequests'
import { validOrderId, vnpayResultPath } from '../services/vnpay'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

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
  }
}

function useOrderDetail(orderId) {
  const [reloadTick, setReloadTick] = useState(0)
  const apiOrder = validOrderId(orderId)
  const response = useOrderRequest(apiOrder ? `/orders/${orderId}` : null, reloadTick)
  const retry = () => setReloadTick((prev) => prev + 1)

  if (!apiOrder) {
    return { order: null, response: { status: 404 }, apiOrder: false, retry }
  }

  return {
    order: response?.data ? normalizeDetailOrder(response.data) : null,
    response,
    apiOrder: true,
    retry,
  }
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

  if (!response?.data) return <OrderRequestNotice response={response} onRetry={retry} />

  const orders = response.data.items
  const totalPages = response.data.totalPages

  return (
    <OrderLayout title="Lịch sử đơn hàng">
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
      {totalPages > 1 && (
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

export function OrderConfirmationPage() {
  const { orderId } = useParams()
  const { state } = useLocation()
  const { order, response, apiOrder, retry } = useOrderDetail(orderId)
  if (!order) return apiOrder ? <OrderRequestNotice response={response} onRetry={retry} /> : <OrderUnavailable />
  if (order.paymentMethod === 'vnpay') {
    return <Navigate to={vnpayResultPath(orderId)} replace />
  }

  return (
    <OrderLayout title="Xác nhận đơn hàng" trail={ordersTrail}>
      <section className="order-card order-notice order-confirmation">
        <span className="order-notice-icon order-success"><Check size={32} aria-hidden="true" /></span>
        <h2>Đặt hàng thành công</h2>
        <p>Đơn COD đang chờ xác nhận. Bạn sẽ thanh toán khi nhận hàng.</p>
        {state?.paymentMismatch && <p role="alert" className="order-field-error">Máy chủ đã ghi nhận đơn COD. Chưa có giao dịch VNPay cho đơn này.</p>}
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
  const { order, response, apiOrder, retry } = useOrderDetail(orderId)
  if (!order) return apiOrder ? <OrderRequestNotice response={response} onRetry={retry} /> : <OrderUnavailable />

  const { recipientName, phone, addressLine } = order.shippingAddress
  return (
    <OrderLayout title={`Đơn hàng ${order.orderNumber}`} trail={ordersTrail}>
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
        </div>
        <aside className="order-card order-summary" aria-labelledby="order-summary-title">
          <h2 id="order-summary-title">Thông tin đơn hàng</h2>
          <dl className="order-address">
            <div><dt>Trạng thái đơn</dt><dd><OrderStatus status={order.orderStatus} /></dd></div>
            <div><dt>Thanh toán</dt><dd>{paymentLabel(order)}</dd></div>
          </dl>
          <OrderTotals amounts={order} label={order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Cần thanh toán'} />
          <div className="order-action-row">
            {order.paymentMethod === 'vnpay' && (
              <Link className="button-primary" to={vnpayResultPath(orderId)}>Xem kết quả VNPay</Link>
            )}
            <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
          </div>
        </aside>
      </div>
    </OrderLayout>
  )
}
