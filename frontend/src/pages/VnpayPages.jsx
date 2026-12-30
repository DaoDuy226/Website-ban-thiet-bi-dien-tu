import { Check, CircleX, Clock3 } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link, Navigate, useLocation, useParams } from 'react-router-dom'
import { apiClient, getAccessToken, useAccessToken } from '../api/client'
import { OrderLayout, OrderNotice } from '../components/OrderUI'
import { formatMoney, formatOrderDate } from '../data/orders'
import { shouldPollVnpay, vnpayLabel, vnpayPaymentView, vnpayRequestMessage } from '../data/vnpayPayment'
import { useOrderRequest } from '../services/orderRequests'
import { forgetVnpayOrder, retryVnpayOrder, validOrderId, vnpayGatewayUrl, vnpayReplayKey, vnpayResultPath } from '../services/vnpay'

const trail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]
const paymentNotices = {
  paid: { Icon: Check, tone: 'success', title: 'Thanh toán thành công', message: 'Đơn hàng đã được ghi nhận thanh toán trên máy chủ.' },
  latePayment: { Icon: CircleX, tone: 'failed', title: 'Đã nhận thanh toán cho đơn đã hủy', message: 'Đơn hàng vẫn ở trạng thái đã hủy. Vui lòng liên hệ cửa hàng để được đối soát và hỗ trợ hoàn tiền.' },
  cancelled: { Icon: CircleX, tone: 'failed', title: 'Đơn hàng đã hủy', message: 'Đơn này đã kết thúc.' },
  expired: { Icon: Clock3, tone: 'waiting', title: 'Phiên thanh toán đã hết hạn', message: 'Không thể tạo phiên thanh toán mới cho đơn này. Hãy kiểm tra trạng thái đơn hoặc liên hệ cửa hàng để được hỗ trợ.' },
  waiting: { Icon: Clock3, tone: 'waiting', title: 'Chưa có xác nhận thanh toán', message: 'Máy chủ chưa xác nhận đã nhận tiền. Hãy kiểm tra lại trạng thái đơn.' },
}

export function VnpayReturnPage() {
  const { search } = useLocation()
  const [response, setResponse] = useState(null)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    if (!search) return
    const controller = new AbortController()
    apiClient.get('/payments/vnpay/return' + search, { signal: controller.signal, skipAuth: true })
      .then(({ data }) => {
        if (!controller.signal.aborted) setResponse({ search, attempt, orderId: data.orderId, status: 200, message: '' })
      })
      .catch((requestError) => {
        if (controller.signal.aborted) return
        const problem = requestError.response?.data
        const status = requestError.response?.status ?? 0
        const message = vnpayRequestMessage(status, problem?.code, 'return')
        setResponse({ search, attempt, orderId: null, status, message: typeof message === 'string' ? message.trim() : '' })
      })
    return () => controller.abort()
  }, [search, attempt])

  const current = response?.search === search && response.attempt === attempt ? response : null
  if (validOrderId(current?.orderId)) return <Navigate to={vnpayResultPath(current.orderId)} replace />
  const canRetry = Boolean(search && current && (current.status === 0 || current.status >= 500))

  return (
    <OrderLayout title="Kết quả thanh toán VNPay" trail={trail}>
      {search && !current ? <p role="status">Đang kiểm tra giao dịch với máy chủ…</p> : (
        <section className="order-card order-notice">
          <h2>Chưa xác nhận được giao dịch</h2>
          <p>{current?.message || 'Mở đơn hàng để kiểm tra trạng thái trước khi thanh toán lại.'}</p>
          <div className="order-actions">
            {canRetry && <button type="button" className="button-primary" onClick={() => setAttempt((value) => value + 1)}>Thử lại</button>}
            <Link to="/orders" className="order-secondary">Về lịch sử đơn hàng</Link>
          </div>
        </section>
      )}
    </OrderLayout>
  )
}

export function VnpayOrderPaymentPage() {
  const { orderId } = useParams()
  const token = useAccessToken()
  return <VnpayOrderPayment key={JSON.stringify([orderId, token])} orderId={orderId} token={token} />
}

function VnpayOrderPayment({ orderId, token }) {
  const { state } = useLocation()
  const validId = validOrderId(orderId)
  const [attempt, setAttempt] = useState(0)
  const [retrying, setRetrying] = useState(false)
  const [error, setError] = useState('')
  const [clock, setClock] = useState(Date.now)
  const inFlight = useRef(false)
  const response = useOrderRequest(validId ? '/orders/' + orderId : null, attempt, { pollWhen: shouldPollVnpay, keepPrevious: true })
  const order = response?.data
  const expiresAt = Date.parse(order?.paymentExpiresAt)
  const isTerminal = Boolean(order && order.paymentMethod === 'vnpay' && (order.paymentStatus === 'paid' || order.orderStatus === 'cancelled'))

  useEffect(() => {
    if (!Number.isFinite(expiresAt)) return
    const wait = expiresAt - Date.now()
    const timer = window.setTimeout(() => setClock(Date.now()), Math.max(0, Math.min(wait, 2147483647)))
    return () => window.clearTimeout(timer)
  }, [expiresAt])

  useEffect(() => {
    if (isTerminal) forgetVnpayOrder(order)
  }, [isTerminal, order])

  function refresh() {
    setClock(Date.now())
    setAttempt((value) => value + 1)
  }

  async function retry(currentOrder, replayKey) {
    if (!currentOrder || !replayKey || inFlight.current) return
    if (!vnpayPaymentView(currentOrder, Date.now()).canPay) {
      refresh()
      return
    }
    inFlight.current = true
    setRetrying(true)
    setError('')
    try {
      const updated = await retryVnpayOrder(currentOrder, replayKey)
      if (token !== getAccessToken()) return
      if (updated.orderId === currentOrder.orderId && updated.paymentMethod === 'vnpay') {
        refresh()
      } else {
        setError('Máy chủ trả về một đơn khác. Hãy kiểm tra trong lịch sử đơn hàng.')
      }
    } catch (requestError) {
      if (token !== getAccessToken()) return
      const { status: httpStatus, data: problem } = requestError.response ?? {}
      setError(vnpayRequestMessage(httpStatus, problem?.code))
      if (requestError.response?.status === 409) refresh()
    } finally {
      setRetrying(false)
      inFlight.current = false
    }
  }

  let content
  if (!validId || response?.status === 404 || (order && order.paymentMethod !== 'vnpay')) {
    content = <OrderNotice title="Không tìm thấy đơn thanh toán VNPay" message="Kiểm tra mã đơn hoặc chọn lại từ lịch sử đơn hàng." to="/orders" action="Về lịch sử đơn hàng" />
  } else if (response?.status === 401) {
    content = (
      <section className="order-card order-notice">
        <h2>Đăng nhập để xem thanh toán</h2>
        <p>Hãy dùng tài khoản đã đặt đơn này.</p>
        <Link className="button-primary" to="/login" state={{ orderReturnTo: vnpayResultPath(orderId) }}>Đăng nhập</Link>
      </section>
    )
  } else if (!response) {
    content = <p role="status">Đang tải trạng thái đơn…</p>
  } else if (!order) {
    content = (
      <section className="order-card order-notice">
        <p role="alert">{response.status === 403 ? 'Tài khoản này không thể xem giao dịch.' : 'Chưa tải được trạng thái thanh toán.'}</p>
        <button className="button-primary" type="button" onClick={() => { setError(''); refresh() }}>Thử tải lại</button>
      </section>
    )
  } else {
    const { status, canPay, payable } = vnpayPaymentView(order, clock)
    const gateway = canPay && !response.refreshing ? vnpayGatewayUrl(order.paymentUrl) : null
    const replayKey = canPay && !response.refreshing && !order.paymentUrl ? vnpayReplayKey(order) : null
    const { Icon, tone, title, message } = paymentNotices[status]

    content = (
      <section className="order-card order-notice order-confirmation">
        <span className={'order-notice-icon order-' + tone}><Icon size={30} aria-hidden="true" /></span>
        <h2 aria-live="polite">{title}</h2>
        <p>{gateway ? 'Bạn có thể tiếp tục tại cổng VNPay hoặc kiểm tra xem máy chủ đã xác nhận giao dịch chưa.' : message}</p>
        {payable && state?.amountChanged && <p role="status">Tổng tiền đã thay đổi. Hãy xem lại số tiền bên dưới trước khi thanh toán.</p>}
        <dl className="payment-receipt" aria-label="Thông tin thanh toán">
          <div><dt>Mã đơn hàng</dt><dd>{order.orderNumber}</dd></div>
          <div><dt>Phương thức</dt><dd>{vnpayLabel}</dd></div>
          {order.txnRef && <div><dt>Mã giao dịch</dt><dd>{order.txnRef}</dd></div>}
          {payable && Number.isFinite(expiresAt) && (
            <div><dt>Hạn thanh toán</dt><dd><time dateTime={order.paymentExpiresAt}>{formatOrderDate(expiresAt)}</time></dd></div>
          )}
          <div className="payment-receipt-total"><dt>Số tiền đơn hàng</dt><dd>{formatMoney(order.totalAmount)}</dd></div>
        </dl>
        <div className="order-actions">
          {gateway && <a className="button-primary" href={gateway}>Tiếp tục đến VNPay</a>}
          {replayKey && <button type="button" className="button-primary" disabled={retrying} onClick={() => retry(order, replayKey)}>{retrying ? 'Đang mở phiên…' : 'Tạo phiên thanh toán mới'}</button>}
          {payable && <button type="button" className="order-secondary" disabled={retrying || response.refreshing} onClick={() => { setError(''); refresh() }}>Kiểm tra trạng thái</button>}
          <Link className={status === 'paid' ? 'button-primary' : 'order-secondary'} to={'/orders/' + orderId}>Xem chi tiết đơn</Link>
          <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
        </div>
        {response.pollError && <p role="status">Chưa thể tự cập nhật. Bạn có thể kiểm tra lại trạng thái.</p>}
        {error && status !== 'paid' && <p role="alert" className="order-field-error">{error}</p>}
      </section>
    )
  }

  return <OrderLayout title="Kết quả thanh toán VNPay" trail={trail}>{content}</OrderLayout>
}
