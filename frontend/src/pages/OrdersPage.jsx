import { Check, ChevronRight } from 'lucide-react'
import { Link, useParams } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals } from '../components/OrderUI'
import { formatMoney, formatOrderDate, readOrder, readOrders } from '../data/orders'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

export function OrderHistoryPage() {
  const orders = readOrders()
  return (
    <OrderLayout title="Lịch sử đơn hàng" description="Xem lại các đơn COD đã đặt trên trình duyệt này.">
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
              <div><OrderStatus /><span>COD · Chưa thanh toán</span></div>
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

export function OrderConfirmationPage() {
  const { orderId } = useParams()
  const order = readOrder(orderId)
  if (!order) return <OrderUnavailable />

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
            <div><dt>Trạng thái đơn</dt><dd><OrderStatus /></dd></div>
            <div><dt>Thanh toán</dt><dd>COD · Chưa thanh toán</dd></div>
          </dl>
          <OrderTotals amounts={order} label="Cần thanh toán" />
          <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
        </aside>
      </div>
    </OrderLayout>
  )
}
