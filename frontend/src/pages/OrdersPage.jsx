import { Check, ChevronRight } from 'lucide-react'
import { Link, Navigate, useParams } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals, PaymentStatus } from '../components/OrderUI'
import { formatMoney, formatOrderDate, getLatestPayment, getPaymentStatus, readOrder, readOrders } from '../data/orders'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

function paymentLabel(order) {
  const method = order.paymentMethod === 'vnpay' ? 'VNPay' : 'COD'
  return `${method} · ${order.paymentStatus === 'paid' ? 'Đã thanh toán' : 'Chưa thanh toán'}`
}

export function OrderHistoryPage() {
  const orders = readOrders()
  return (
    <OrderLayout title="Lịch sử đơn hàng" description="Xem lại các đơn đã đặt trên trình duyệt này.">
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
    </OrderLayout>
  )
}

function OrderUnavailable() {
  return (
    <OrderLayout title="Không tìm thấy đơn hàng" trail={ordersTrail}>
      <OrderNotice title="Đơn hàng không có trên trình duyệt này" message="Kiểm tra mã đơn hoặc chọn một đơn từ lịch sử." to="/orders" action="Về lịch sử đơn hàng" />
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
  const order = readOrder(orderId)
  if (!order) return <OrderUnavailable />
  if (order.paymentMethod === 'vnpay') {
    const payment = getLatestPayment(order)
    return payment
      ? <Navigate to={`/orders/${orderId}/payments/${payment.paymentId}`} replace />
      : <OrderUnavailable />
  }

  return (
    <OrderLayout title="Xác nhận đơn hàng" trail={ordersTrail}>
      <section className="order-card order-notice order-confirmation">
        <span className="order-notice-icon order-success"><Check size={32} aria-hidden="true" /></span>
        <h2>Đặt hàng thành công</h2>
        <p>Đơn COD đang chờ xác nhận. Bạn sẽ thanh toán khi nhận hàng.</p>
        <div className="order-confirmation-code">
          <div><span>Mã đơn</span><strong>{order.orderNumber}</strong></div>
          <strong>{formatMoney(order.totalAmount)}</strong>
        </div>
        <OrderStatus />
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
  const order = readOrder(orderId)
  if (!order) return <OrderUnavailable />

  const { recipientName, phone, addressLine } = order.shippingAddress
  const payment = getLatestPayment(order)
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
