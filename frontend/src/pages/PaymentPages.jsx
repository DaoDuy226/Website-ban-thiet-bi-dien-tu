import { Check, CircleX, Clock3 } from 'lucide-react'
import generateQr from 'qrcode-generator'
import { useEffect, useMemo, useReducer, useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom'
import { OrderLayout, OrderNotice } from '../components/OrderUI'
import { beginMockPayment, formatMoney, formatOrderDate, getLatestPayment, getPaymentStatus, readOrder, resolveMockPayment } from '../data/orders'

const trail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]
const results = {
  pending: { title: 'Đang xác nhận thanh toán', message: 'Đơn vẫn chờ thanh toán. Bạn có thể kiểm tra trạng thái hoặc tiếp tục giao dịch.', Icon: Clock3, tone: 'waiting' },
  succeeded: { title: 'Thanh toán thành công', message: 'Bạn có thể theo dõi trạng thái xử lý trong chi tiết đơn hàng.', Icon: Check, tone: 'success' },
  failed: { title: 'Thanh toán thất bại', message: 'Đơn hàng vẫn được lưu. Bạn có thể thử lại nếu đơn còn chờ thanh toán.', Icon: CircleX, tone: 'failed' },
  cancelled: { title: 'Thanh toán đã hủy', message: 'Đơn hàng vẫn được lưu để bạn có thể hoàn tất thanh toán sau.', Icon: CircleX, tone: 'failed' },
  expired: { title: 'Thanh toán đã hết hạn', message: 'Bạn có thể tạo lần thanh toán mới nếu đơn còn chờ thanh toán.', Icon: Clock3, tone: 'waiting' },
}
const demoChoices = [
  { outcome: 'succeeded', label: 'Thành công' },
  { outcome: 'failed', label: 'Thất bại' },
  { outcome: 'cancelled', label: 'Hủy thanh toán' },
  { outcome: 'expired', label: 'Hết hạn' },
]

function usePaymentRecord(orderId, paymentId) {
  const [, refresh] = useReducer((version) => version + 1, 0)
  const order = readOrder(orderId)
  const payment = order?.payments?.find((entry) => entry.paymentId === paymentId)
  const status = payment && getPaymentStatus(payment)
  const expiresAt = payment?.expiresAt

  useEffect(() => {
    function readChanges(event) {
      if (event.key === null || event.key.endsWith(`:${orderId}`)) refresh()
    }

    window.addEventListener('storage', readChanges)
    const remaining = Date.parse(expiresAt) - Date.now()
    const timeout = status === 'pending' && Number.isFinite(remaining)
      ? window.setTimeout(refresh, Math.max(1, remaining + 25))
      : undefined
    return () => {
      window.removeEventListener('storage', readChanges)
      window.clearTimeout(timeout)
    }
  }, [expiresAt, orderId, status])

  return { order, payment, status }
}

function PaymentUnavailable() {
  return (
    <OrderLayout title="Không tìm thấy giao dịch" trail={trail}>
      <OrderNotice title="Giao dịch không có trên trình duyệt này" message="Mở chi tiết đơn hàng để xem lần thanh toán gần nhất." to="/orders" action="Về lịch sử đơn hàng" />
    </OrderLayout>
  )
}

function PaymentReceipt({ order, payment, status }) {
  const timestamp = {
    pending: payment.expiresAt,
    expired: payment.finishedAt ?? payment.expiresAt,
    succeeded: payment.paidAt,
    failed: payment.finishedAt,
    cancelled: payment.finishedAt,
  }[status]
  const dateLabel = {
    pending: 'Hạn thanh toán',
    expired: 'Thời điểm hết hạn',
    succeeded: 'Thời điểm thanh toán',
    failed: 'Thời điểm cập nhật',
    cancelled: 'Thời điểm hủy',
  }[status]

  return (
    <dl className="payment-receipt" aria-label="Thông tin giao dịch">
      <div><dt>Mã đơn hàng</dt><dd>{order.orderNumber}</dd></div>
      <div><dt>Mã giao dịch</dt><dd>{payment.paymentId.toUpperCase()}</dd></div>
      <div><dt>Phương thức</dt><dd>VNPay</dd></div>
      {Number.isFinite(Date.parse(timestamp)) && (
        <div><dt>{dateLabel}</dt><dd><time dateTime={timestamp}>{formatOrderDate(timestamp)}</time></dd></div>
      )}
      <div className="payment-receipt-total"><dt>Số tiền giao dịch</dt><dd>{formatMoney(payment.amount)}</dd></div>
    </dl>
  )
}

function PaymentQr({ orderNumber, paymentId, amount }) {
  const imageUrl = useMemo(() => {
    const qr = generateQr(0, 'M')
    qr.addData(`MACH | GIAO DICH THU NGHIEM\nDon hang: ${orderNumber}\nGiao dich: ${paymentId.toUpperCase()}\nSo tien: ${amount} VND`)
    qr.make()
    return qr.createDataURL(5, 20)
  }, [amount, orderNumber, paymentId])

  return (
    <figure className="payment-qr">
      <img src={imageUrl} alt={`Mã QR thử nghiệm cho đơn ${orderNumber}`} width="192" height="192" />
      <figcaption>Dùng camera điện thoại để đọc mã.</figcaption>
    </figure>
  )
}

export function MockVnpayPage() {
  const { orderId, paymentId } = useParams()
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const { order, payment, status } = usePaymentRecord(orderId, paymentId)
  const resultPath = `/orders/${orderId}/payments/${paymentId}`
  if (order?.paymentMethod !== 'vnpay' || !payment) return <PaymentUnavailable />
  if (getLatestPayment(order)?.paymentId !== paymentId || status !== 'pending') {
    return <Navigate to={resultPath} replace />
  }

  async function chooseOutcome(outcome) {
    setBusy(true)
    setError('')
    try {
      await resolveMockPayment(orderId, paymentId, outcome)
      navigate(resultPath, { replace: true })
    } catch {
      setError('Trình duyệt chưa lưu được kết quả. Hãy thử lại.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <OrderLayout title="Thanh toán qua VNPay" trail={trail}>
      <section className="order-card order-notice order-confirmation payment-qr-card">
        <span className="payment-environment">Chế độ thử nghiệm</span>
        <h2>Quét mã QR</h2>
        <p>Mã chứa thông tin giao dịch để kiểm thử. Quét mã không phát sinh thanh toán.</p>
        <div className="payment-qr-layout">
          <PaymentQr orderNumber={order.orderNumber} paymentId={paymentId} amount={payment.amount} />
          <PaymentReceipt order={order} payment={payment} status={status} />
        </div>
        <fieldset className="payment-test-controls">
          <legend>Chọn kết quả thử nghiệm</legend>
          <div className="order-demo-actions">
            {demoChoices.map(({ outcome, label }) => (
              <button className={outcome === 'succeeded' ? 'button-primary' : 'order-secondary'} disabled={busy} key={outcome} type="button" onClick={() => chooseOutcome(outcome)}>{label}</button>
            ))}
          </div>
        </fieldset>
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
  const { order, payment, status } = usePaymentRecord(orderId, paymentId)
  if (!payment || order.paymentMethod !== 'vnpay') return <PaymentUnavailable />

  const result = results[status]
  if (!result) return <PaymentUnavailable />

  const latest = getLatestPayment(order)
  const isCurrent = latest.paymentId === paymentId
  const latestPath = `/orders/${orderId}/payments/${latest.paymentId}`
  const isUnpaid = order.orderStatus === 'pending_payment' && order.paymentStatus === 'unpaid'
  const canContinue = isUnpaid && getPaymentStatus(latest) === 'pending'
  const canRetry = isUnpaid && !canContinue
  const paidOnAnotherAttempt = order.paymentStatus === 'paid' && !isCurrent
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
        <span className="payment-environment">Chế độ thử nghiệm</span>
        <h2 aria-live="polite">{title}</h2>
        <p>{paidOnAnotherAttempt ? 'Đơn hàng đã được thanh toán ở một giao dịch sau.' : message}</p>
        <PaymentReceipt order={order} payment={payment} status={status} />
        {status === 'pending' && checkedAt && <p className="order-payment-check" role="status">Kiểm tra lần cuối lúc {formatOrderDate(checkedAt)}.</p>}
        <div className="order-actions">
          {canContinue && <Link className="button-primary" to={`${latestPath}/demo`}>Mở mã QR</Link>}
          {status === 'pending' && <button className="order-secondary" type="button" onClick={() => setCheckedAt(new Date())}>Kiểm tra trạng thái</button>}
          {canRetry && <button className="button-primary" type="button" disabled={busy} onClick={retry}>Thử thanh toán lại</button>}
          {paidOnAnotherAttempt && <Link className="button-primary" to={latestPath}>Xem giao dịch đã thanh toán</Link>}
          <Link className={status === 'succeeded' ? 'button-primary' : 'order-secondary'} to={`/orders/${orderId}`}>Xem chi tiết đơn</Link>
          <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
        </div>
        {error && <p className="order-field-error" role="alert">{error}</p>}
      </section>
    </OrderLayout>
  )
}
