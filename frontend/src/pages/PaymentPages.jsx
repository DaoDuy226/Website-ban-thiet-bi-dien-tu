import { Check, CircleX, Clock3, WalletCards } from 'lucide-react'
import { useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom'
import { OrderLayout, OrderNotice } from '../components/OrderUI'
import { beginMockPayment, formatMoney, formatOrderDate, getLatestPayment, getPaymentStatus, readOrder, resolveMockPayment } from '../data/orders'

const trail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]
const results = {
  pending: { title: 'Đang xác nhận thanh toán', message: 'Chưa ghi nhận thanh toán cho đơn hàng này.', Icon: Clock3, tone: 'waiting' },
  succeeded: { title: 'Thanh toán thành công', message: 'Đơn hàng đã được thanh toán và đang chờ xác nhận đơn.', Icon: Check, tone: 'success' },
  failed: { title: 'Thanh toán thất bại', message: 'Lần thanh toán này không thành công.', Icon: CircleX, tone: 'failed' },
  cancelled: { title: 'Thanh toán đã hủy', message: 'Bạn đã hủy lần thanh toán này.', Icon: CircleX, tone: 'failed' },
  expired: { title: 'Thanh toán đã hết hạn', message: 'Lần thanh toán này đã hết thời gian xử lý.', Icon: Clock3, tone: 'waiting' },
}
const demoChoices = [
  { outcome: 'succeeded', label: 'Mô phỏng thành công' },
  { outcome: 'failed', label: 'Mô phỏng thất bại' },
  { outcome: 'cancelled', label: 'Mô phỏng hủy' },
  { outcome: 'expired', label: 'Mô phỏng hết hạn' },
]

function PaymentUnavailable() {
  return (
    <OrderLayout title="Không tìm thấy giao dịch" trail={trail}>
      <OrderNotice title="Giao dịch không có trên trình duyệt này" message="Mở chi tiết đơn hàng để xem lần thanh toán gần nhất." to="/orders" action="Về lịch sử đơn hàng" />
    </OrderLayout>
  )
}

function PaymentAmount({ order, payment }) {
  return (
    <div className="order-confirmation-code">
      <div><span>Mã đơn</span><strong>{order.orderNumber}</strong></div>
      <div><span>Số tiền giao dịch</span><strong>{formatMoney(payment.amount)}</strong></div>
    </div>
  )
}

export function MockVnpayPage() {
  const { orderId, paymentId } = useParams()
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const order = readOrder(orderId)
  const payment = getLatestPayment(order)
  const resultPath = `/orders/${orderId}/payments/${paymentId}`
  if (order?.paymentMethod !== 'vnpay' || !payment) return <PaymentUnavailable />
  if (payment.paymentId !== paymentId || getPaymentStatus(payment) !== 'pending') {
    return <Navigate to={resultPath} replace />
  }

  async function chooseOutcome(outcome) {
    setBusy(true)
    setError('')
    try {
      await resolveMockPayment(orderId, paymentId, outcome)
      navigate(resultPath, { replace: true })
    } catch {
      setError('Trình duyệt chưa lưu được kết quả mô phỏng. Hãy thử lại.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <OrderLayout title="VNPay mô phỏng" trail={trail}>
      <section className="order-card order-notice order-confirmation">
        <span className="order-notice-icon"><WalletCards size={28} aria-hidden="true" /></span>
        <h2>Chọn kết quả giao dịch mẫu</h2>
        <p>Giao dịch mô phỏng không trừ tiền và không yêu cầu thông tin thẻ.</p>
        <PaymentAmount order={order} payment={payment} />
        <div className="order-demo-actions">
          {demoChoices.map(({ outcome, label }) => (
            <button className={outcome === 'succeeded' ? 'button-primary' : 'order-secondary'} disabled={busy} key={outcome} type="button" onClick={() => chooseOutcome(outcome)}>{label}</button>
          ))}
        </div>
        <Link className="order-back" to={resultPath}>Giữ trạng thái đang xác nhận</Link>
        {error && <p className="order-field-error" role="alert">{error}</p>}
      </section>
    </OrderLayout>
  )
}

export function PaymentResultPage() {
  const { orderId, paymentId } = useParams()
  const navigate = useNavigate()
  const [checkedAt, setCheckedAt] = useState(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const order = readOrder(orderId)
  const payment = order?.payments?.find((entry) => entry.paymentId === paymentId)
  const resultPath = `/orders/${orderId}/payments/${paymentId}`
  if (!payment || order.paymentMethod !== 'vnpay') return <PaymentUnavailable />

  const status = getPaymentStatus(payment)
  const result = results[status]
  if (!result) return <PaymentUnavailable />

  const canRetry = status !== 'pending' && order.orderStatus === 'pending_payment' && order.paymentStatus === 'unpaid'
  const { title, message, Icon, tone } = result

  async function retry() {
    setBusy(true)
    setError('')
    try {
      const nextPayment = await beginMockPayment(orderId)
      navigate(`/orders/${orderId}/payments/${nextPayment.paymentId}/demo`)
    } catch {
      setError('Chưa thể thử lại thanh toán. Hãy kiểm tra trạng thái đơn và thử lại.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <OrderLayout title="Kết quả thanh toán" trail={trail}>
      <section className="order-card order-notice order-confirmation">
        <span className={`order-notice-icon order-${tone}`}><Icon size={30} aria-hidden="true" /></span>
        <h2>{title}</h2>
        <p>{message} Đây là kết quả mô phỏng VNPay.</p>
        <PaymentAmount order={order} payment={payment} />
        {status === 'pending' && <p className="order-payment-check">Hết hạn lúc {formatOrderDate(payment.expiresAt)}</p>}
        {status === 'pending' && checkedAt && <p className="order-payment-check" role="status">Đã kiểm tra lại lúc {formatOrderDate(checkedAt)}.</p>}
        <div className="order-actions">
          {status === 'pending' && (
            <>
              <Link className="button-primary" to={`${resultPath}/demo`}>Tiếp tục mô phỏng</Link>
              <button className="order-secondary" type="button" onClick={() => setCheckedAt(new Date())}>Kiểm tra lại</button>
            </>
          )}
          {canRetry && <button className="button-primary" type="button" disabled={busy} onClick={retry}>Thử thanh toán lại</button>}
          <Link className={status === 'succeeded' ? 'button-primary' : 'order-secondary'} to={`/orders/${orderId}`}>Xem chi tiết đơn</Link>
          <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
        </div>
        {error && <p className="order-field-error" role="alert">{error}</p>}
      </section>
    </OrderLayout>
  )
}
