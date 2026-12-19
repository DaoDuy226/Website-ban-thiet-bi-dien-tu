import { ChevronRight, Package, ReceiptText } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { formatMoney } from '../data/orders'
import './OrderUI.css'

export function OrderLayout({ title, description, trail = [], children }) {
  const heading = useRef(null)
  const { pathname } = useLocation()

  useEffect(() => {
    heading.current.focus({ preventScroll: true })
    window.scrollTo({ top: 0, behavior: 'instant' })
  }, [pathname])

  return (
    <div className="order-page">
      <div className="container">
        <nav aria-label="Đường dẫn" className="order-breadcrumb">
          <Link to="/">Trang chủ</Link>
          {trail.map(({ label, to }) => (
            <span key={to}><ChevronRight size={14} aria-hidden="true" /><Link to={to}>{label}</Link></span>
          ))}
          <span aria-current="page"><ChevronRight size={14} aria-hidden="true" />{title}</span>
        </nav>
        <h1 ref={heading} tabIndex={-1}>{title}</h1>
        {description && <p className="order-intro">{description}</p>}
        {children}
      </div>
    </div>
  )
}

export function OrderNotice({ title, message, to, action }) {
  return (
    <section className="order-card order-notice">
      <span className="order-notice-icon"><ReceiptText size={27} aria-hidden="true" /></span>
      <h2>{title}</h2>
      <p>{message}</p>
      <Link className="button-primary" to={to}>{action}</Link>
    </section>
  )
}

function OrderProductImage({ image }) {
  const [failed, setFailed] = useState(false)
  return (
    <span className="order-product-image" aria-hidden="true">
      {image && !failed ? <img alt="" src={image} onError={() => setFailed(true)} /> : <Package size={20} />}
    </span>
  )
}

export function OrderLines({ items, showUnitPrice = false }) {
  return (
    <ul className="order-lines">
      {items.map((item) => (
        <li key={item.variantId ?? item.productId}>
          <OrderProductImage image={item.image} />
          <div className="order-product">
            <strong>{item.productName}</strong>
            <span>{item.variantName}</span>
            <span>Số lượng {item.quantity}{showUnitPrice && ` · Đơn giá ${formatMoney(item.unitPrice)}`}</span>
          </div>
          <strong className="order-line-total">{formatMoney(item.lineTotal)}</strong>
        </li>
      ))}
    </ul>
  )
}

export function OrderTotals({ amounts, label = 'Tổng thanh toán', announceTotal }) {
  const { subtotal, shippingFee, couponCode, discountAmount, totalAmount } = amounts
  return (
    <dl className="order-totals">
      <div><dt>Tạm tính</dt><dd>{formatMoney(subtotal)}</dd></div>
      <div><dt>Phí giao hàng</dt><dd>{shippingFee ? formatMoney(shippingFee) : 'Miễn phí'}</dd></div>
      {discountAmount > 0 && <div className="order-discount"><dt>Giảm giá ({couponCode})</dt><dd>{formatMoney(-discountAmount)}</dd></div>}
      <div className="order-total"><dt>{label}</dt><dd aria-live={announceTotal ? 'polite' : undefined}>{formatMoney(totalAmount)}</dd></div>
    </dl>
  )
}

const orderStatusLabels = {
  pending_payment: 'Chờ thanh toán',
  pending_confirmation: 'Chờ xác nhận',
  confirmed: 'Đã xác nhận',
  shipping: 'Đang giao',
  delivered: 'Đã giao',
  cancelled: 'Đã hủy',
}

export function OrderStatus({ status = 'pending_confirmation' }) {
  return <span className="order-status">{orderStatusLabels[status] ?? 'Đang xử lý'}</span>
}

const paymentLabels = {
  pending: 'Đang xác nhận',
  succeeded: 'Thành công',
  failed: 'Thất bại',
  cancelled: 'Đã hủy',
  expired: 'Hết hạn',
}

export function PaymentStatus({ status }) {
  return <span className={`order-status order-payment-status order-payment-status-${status}`}>{paymentLabels[status]}</span>
}
