import { Check, ChevronRight } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link, Navigate, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { apiClient, useAccessToken } from '../api/client'
import { OrderLayout, OrderLines, OrderNotice, OrderStatus, OrderTotals } from '../components/OrderUI'
import { formatMoney, formatOrderDate } from '../data/orders'
import { useOrderRequest } from '../services/orderRequests'
import { validOrderId, vnpayResultPath } from '../services/vnpay'

const ordersTrail = [{ to: '/orders', label: 'Lịch sử đơn hàng' }]

function OrderRequestNotice({ response, onRetry, message }) {
  if (response?.status === 404 && !message) return <OrderUnavailable />
  return (
    <OrderLayout title="Đơn hàng" trail={ordersTrail}>
      {message && <p role="alert" className="order-field-error">{message}</p>}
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
  const [searchParams, setSearchParams] = useSearchParams()
  const [reloadTick, setReloadTick] = useState(0)
  const page = Math.max(1, Number.parseInt(searchParams.get('page'), 10) || 1)
  const response = useOrderRequest(`/orders?page=${page}`, reloadTick)
  const retry = () => setReloadTick((prev) => prev + 1)
  const lastPage = response?.data ? Math.max(1, response.data.totalPages) : null
  useEffect(() => {
    if (lastPage !== null && page > lastPage) {
      const next = new URLSearchParams(searchParams)
      if (lastPage === 1) next.delete('page')
      else next.set('page', String(lastPage))
      setSearchParams(next, { replace: true })
    }
  }, [lastPage, page, searchParams, setSearchParams])

  if (lastPage !== null && page > lastPage) return <OrderLayout title="Lịch sử đơn hàng"><p role="status">Đang mở trang đơn hàng cuối…</p></OrderLayout>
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
        {state?.amountChanged && <p role="status">Tổng tiền đã thay đổi. Hãy kiểm tra số tiền đã ghi nhận cho đơn bên dưới.</p>}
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
  const token = useAccessToken()
  return <OrderDetail key={JSON.stringify([orderId, token])} orderId={orderId} />
}

function OrderDetail({ orderId }) {
  const { order: loadedOrder, response, apiOrder, retry } = useOrderDetail(orderId)
  const [cancelledOrder, setCancelledOrder] = useState(null)
  const [cancelling, setCancelling] = useState(false)
  const [cancelError, setCancelError] = useState('')
  const cancelDialog = useRef(null)
  const cancelRequest = useRef(null)
  const cancelSuccess = useRef(null)

  useEffect(() => () => cancelRequest.current?.abort(), [])
  useEffect(() => {
    if (cancelledOrder) cancelSuccess.current?.focus()
  }, [cancelledOrder])

  if (!loadedOrder) return apiOrder ? <OrderRequestNotice response={response} onRetry={retry} message={cancelError} /> : <OrderUnavailable />

  const order = cancelledOrder ?? loadedOrder
  const { recipientName, phone, addressLine } = order.shippingAddress
  const isCod = order.paymentMethod === 'cod'
  const isPaid = order.paymentStatus === 'paid'
  const canCancel = isCod && order.orderStatus === 'pending_confirmation' && order.paymentStatus === 'unpaid'
  const unpaidTotalLabel = isCod && order.orderStatus === 'cancelled' ? 'Tổng tiền đơn hàng' : 'Cần thanh toán'

  function openCancelDialog() {
    setCancelError('')
    cancelDialog.current.showModal()
  }

  async function confirmCancellation(event) {
    event.preventDefault()
    if (!canCancel || cancelRequest.current) return

    const controller = new AbortController()
    cancelRequest.current = controller
    setCancelling(true)
    try {
      const { data } = await apiClient.post(`/orders/${orderId}/cancel`, null, {
        signal: controller.signal,
        timeout: 15000,
      })
      if (controller.signal.aborted) return
      cancelDialog.current?.close()
      setCancelledOrder(normalizeDetailOrder(data))
    } catch (error) {
      if (controller.signal.aborted) return
      const { status, data: problem } = error.response ?? {}
      const message = problem?.code === 'ORDER_RESOURCE_RELEASE_FAILED'
        ? 'Không thể hủy đơn an toàn. Vui lòng liên hệ hỗ trợ.'
        : problem?.detail

      cancelDialog.current?.close()
      setCancelError(message || 'Chưa xác nhận được kết quả hủy. Vui lòng kiểm tra lại trạng thái đơn hàng.')
      if (!status || [401, 403, 404, 409].includes(status) || status >= 500) retry()
    } finally {
      cancelRequest.current = null
      if (!controller.signal.aborted) setCancelling(false)
    }
  }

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
          <OrderTotals amounts={order} label={isPaid ? 'Đã thanh toán' : unpaidTotalLabel} />
          {cancelledOrder && (
            <p ref={cancelSuccess} tabIndex={-1} className="order-cancel-success" role="status">
              Đã hủy đơn hàng thành công.
            </p>
          )}
          {cancelError && <p className="order-field-error" role="alert">{cancelError}</p>}
          <div className="order-action-row">
            {order.paymentMethod === 'vnpay' && (
              <Link className="button-primary" to={vnpayResultPath(orderId)}>Xem kết quả VNPay</Link>
            )}
            <Link className="order-secondary" to="/orders">Về lịch sử đơn hàng</Link>
            {canCancel && (
              <button className="order-secondary" type="button" aria-haspopup="dialog" disabled={cancelling} onClick={openCancelDialog}>
                {cancelling ? 'Đang hủy…' : 'Hủy đơn'}
              </button>
            )}
          </div>
          {canCancel && (
            <dialog
              ref={cancelDialog}
              className="order-card order-cancel-dialog"
              aria-labelledby="order-cancel-title"
              aria-describedby="order-cancel-description"
              onCancel={(event) => { if (cancelRequest.current) event.preventDefault() }}
            >
              <form onSubmit={confirmCancellation} aria-busy={cancelling}>
                <h2 id="order-cancel-title">Hủy đơn hàng?</h2>
                <p id="order-cancel-description" className="order-muted">
                  Đơn {order.orderNumber} sẽ không được giao sau khi hủy.
                </p>
                <div className="order-action-row">
                  <button className="order-secondary" type="button" disabled={cancelling} onClick={() => cancelDialog.current.close()}>
                    Giữ đơn hàng
                  </button>
                  <button className="order-secondary order-cancel-confirm" type="submit" disabled={cancelling}>
                    {cancelling ? 'Đang hủy…' : 'Xác nhận hủy'}
                  </button>
                </div>
              </form>
            </dialog>
          )}
        </aside>
      </div>
    </OrderLayout>
  )
}
