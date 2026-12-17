import { ArrowLeft, ChevronLeft, ChevronRight, ClipboardList, Search } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useLocation, useOutletContext, useParams, useSearchParams } from 'react-router-dom'
import { AdminBadge, AdminPageHeading, AdminProductThumb } from '../components/AdminOrdersLayout'
import { availableOrderActions, formatAdminDateTime, formatAdminMoney, orderStatuses, paymentMethods, paymentStatuses } from '../data/adminOrders'

const pageSize = 8

function statusOptions(statuses) {
  return Object.entries(statuses).map(([value, { label }]) => <option value={value} key={value}>{label}</option>)
}

function OrderFilters({ filters, onApply }) {
  function submit(event) {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    const query = new URLSearchParams()
    for (const [key, value] of values) {
      if (value.trim()) query.set(key, value.trim())
    }
    onApply(query)
  }

  return (
    <form className="adm-card adm-filter adm-order-filter" aria-label="Bộ lọc đơn hàng" onSubmit={submit}>
      <div>
        <label htmlFor="adm-order-query">Mã đơn hàng</label>
        <div className="adm-search-field"><Search size={17} aria-hidden="true" /><input id="adm-order-query" name="q" type="search" defaultValue={filters.q} placeholder="Ví dụ DH000512" maxLength={40} /></div>
      </div>
      <div>
        <label htmlFor="adm-order-status">Trạng thái đơn</label>
        <select id="adm-order-status" name="orderStatus" defaultValue={filters.orderStatus}>
          <option value="">Tất cả</option>
          {statusOptions(orderStatuses)}
        </select>
      </div>
      <div>
        <label htmlFor="adm-payment-status">Thanh toán</label>
        <select id="adm-payment-status" name="paymentStatus" defaultValue={filters.paymentStatus}>
          <option value="">Tất cả</option>
          {statusOptions(paymentStatuses)}
        </select>
      </div>
      <div className="adm-filter-actions">
        <button className="adm-button" type="submit">Áp dụng bộ lọc</button>
        <Link className="adm-button adm-button-outline" to="/admin/orders">Xóa bộ lọc</Link>
      </div>
    </form>
  )
}

export function AdminOrderListPage() {
  const { orders } = useOutletContext()
  const [params, setParams] = useSearchParams()
  const { search } = useLocation()
  const selectedOrderStatus = params.get('orderStatus')
  const selectedPaymentStatus = params.get('paymentStatus')
  const filters = {
    q: params.get('q')?.trim() ?? '',
    orderStatus: Object.hasOwn(orderStatuses, selectedOrderStatus) ? selectedOrderStatus : '',
    paymentStatus: Object.hasOwn(paymentStatuses, selectedPaymentStatus) ? selectedPaymentStatus : '',
  }
  const filtered = orders.filter((order) => (
    (!filters.q || order.orderNumber.includes(filters.q.toUpperCase())) &&
    (!filters.orderStatus || order.orderStatus === filters.orderStatus) &&
    (!filters.paymentStatus || order.paymentStatus === filters.paymentStatus)
  )).sort((a, b) => b.createdAt.localeCompare(a.createdAt) || b.orderNumber.localeCompare(a.orderNumber))
  const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize))
  const requestedPage = Number(params.get('page')) || 1
  const page = Number.isInteger(requestedPage) ? Math.max(1, Math.min(pageCount, requestedPage)) : 1
  const start = (page - 1) * pageSize
  const rows = filtered.slice(start, start + pageSize)

  function changePage(number) {
    const next = new URLSearchParams(params)
    if (number === 1) next.delete('page')
    else next.set('page', String(number))
    setParams(next)
  }

  return (
    <>
      <AdminPageHeading title="Quản lý đơn hàng" description="Tra cứu đơn, xem thông tin giao hàng và cập nhật trạng thái xử lý." />
      <OrderFilters key={JSON.stringify(filters)} filters={filters} onApply={setParams} />
      <section className="adm-card adm-order-list" aria-labelledby="adm-order-list-title">
        <div className="adm-card-heading">
          <h2 id="adm-order-list-title">Đơn hàng</h2>
          <span className="adm-muted" aria-live="polite">{filtered.length} kết quả</span>
        </div>
        {rows.length ? (
          <>
            <table className="adm-orders-table" aria-label="Danh sách đơn hàng">
              <thead><tr>
                <th scope="col">Mã đơn</th><th scope="col">Người nhận / ngày đặt</th><th scope="col">Trạng thái đơn</th>
                <th scope="col">Thanh toán</th><th scope="col" className="adm-table-money">Tổng tiền</th><th scope="col"><span className="visually-hidden">Chi tiết</span></th>
              </tr></thead>
              <tbody>
                {rows.map((order) => (
                  <tr key={order.orderId}>
                    <td className="adm-table-id"><strong>{order.orderNumber}</strong></td>
                    <td className="adm-table-customer"><strong>{order.shippingAddress.recipientName}</strong><time dateTime={order.createdAt}>{formatAdminDateTime(order.createdAt)}</time></td>
                    <td data-label="Trạng thái đơn"><AdminBadge item={orderStatuses[order.orderStatus]} /></td>
                    <td data-label="Thanh toán"><AdminBadge item={paymentStatuses[order.paymentStatus]} /><small>{paymentMethods[order.paymentMethod]}</small></td>
                    <td className="adm-table-money" data-label="Tổng tiền"><strong>{formatAdminMoney(order.totalAmount)}</strong></td>
                    <td className="adm-table-action"><Link className="adm-button adm-button-outline" aria-label={`Xem đơn ${order.orderNumber}`} to={`/admin/orders/${order.orderId}${search}`}>Chi tiết</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="adm-pagination">
              <span>Hiển thị {start + 1}–{start + rows.length} trên {filtered.length} đơn</span>
              <nav aria-label="Phân trang đơn hàng">
                <button className="adm-button adm-button-outline adm-icon-button" type="button" disabled={page === 1} aria-label="Trang trước" onClick={() => changePage(page - 1)}><ChevronLeft size={18} /></button>
                <span aria-live="polite">Trang {page}/{pageCount}</span>
                <button className="adm-button adm-button-outline adm-icon-button" type="button" disabled={page === pageCount} aria-label="Trang sau" onClick={() => changePage(page + 1)}><ChevronRight size={18} /></button>
              </nav>
            </div>
          </>
        ) : (
          <div className="adm-empty">
            <ClipboardList size={30} aria-hidden="true" />
            <h3>Không tìm thấy đơn hàng</h3>
            <p>Thử mã đơn khác hoặc xóa bộ lọc.</p>
            <Link className="adm-button adm-button-outline" to="/admin/orders">Xem tất cả đơn</Link>
          </div>
        )}
      </section>
    </>
  )
}

function OrderStatusForm({ order, onUpdate }) {
  const [selected, setSelected] = useState('')
  const [busy, setBusy] = useState(false)
  const running = useRef(false)
  const actions = availableOrderActions(order)
  if (!actions.length) {
    return <p className="adm-muted">{order.orderStatus === 'pending_payment' ? 'Đơn đang chờ VNPay xác nhận thanh toán.' : 'Đơn đã kết thúc quy trình xử lý.'}</p>
  }

  async function submit(event) {
    event.preventDefault()
    if (running.current || !selected) return
    running.current = true
    setBusy(true)
    try {
      await onUpdate(selected)
    } finally {
      running.current = false
      setBusy(false)
    }
  }

  const isCodDelivery = selected === 'delivered' && order.paymentMethod === 'cod' && order.paymentStatus === 'unpaid'
  const isCancellation = selected === 'cancelled'
  return (
    <form className="adm-status-form" onSubmit={submit}>
      <label htmlFor="adm-next-status">Thao tác xử lý</label>
      <select id="adm-next-status" value={selected} onChange={(event) => setSelected(event.target.value)} required>
        <option value="">Chọn thao tác</option>
        {actions.map(({ status, label }) => <option key={status} value={status}>{label}</option>)}
      </select>
      {isCodDelivery && <p className="adm-message">Xác nhận khi đã giao hàng và thu đủ {formatAdminMoney(order.totalAmount)}.</p>}
      {isCancellation && <p className="adm-message">Đơn đã hủy sẽ kết thúc quy trình xử lý.</p>}
      <button className={`adm-button${isCancellation ? ' adm-button-danger' : ''}`} type="submit" disabled={!selected || busy}>
        {isCancellation ? 'Xác nhận hủy đơn' : 'Cập nhật trạng thái'}
      </button>
    </form>
  )
}

export function AdminOrderDetailPage() {
  const { orderId } = useParams()
  const { search } = useLocation()
  const { orders, changeStatus } = useOutletContext()
  const [outcome, setOutcome] = useState(null)
  const order = orders.find((entry) => entry.orderId === orderId)
  const listPath = `/admin/orders${search}`
  const back = <Link className="adm-button adm-button-outline" to={listPath}><ArrowLeft size={17} aria-hidden="true" /> Về danh sách</Link>
  if (!order) return <AdminPageHeading title="Không tìm thấy đơn hàng" description="Đơn hàng này chưa có trong danh sách quản trị." action={back} />

  const { recipientName, phone, addressLine } = order.shippingAddress
  async function onUpdate(nextStatus) {
    setOutcome(null)
    try {
      const result = await changeStatus(orderId, order.orderStatus, nextStatus)
      setOutcome(result.error
        ? { error: result.error }
        : { message: `Đã cập nhật đơn sang “${orderStatuses[result.updated.orderStatus].label}”.` })
    } catch {
      setOutcome({ error: 'Trình duyệt chưa lưu được thay đổi. Hãy thử lại.' })
    }
  }

  return (
    <>
      <AdminPageHeading title={`Đơn hàng ${order.orderNumber}`} description={<>Ngày đặt <time dateTime={order.createdAt}>{formatAdminDateTime(order.createdAt)}</time></>} action={back} />
      <div className="adm-detail-grid">
        <div className="adm-detail-stack">
          <section className="adm-card">
            <h2>Sản phẩm đã đặt</h2>
            <ul className="adm-items">
              {order.items.map((item) => (
                <li key={item.productId}>
                  <AdminProductThumb image={item.image} />
                  <div><strong>{item.productName}</strong><span>{item.variantName}</span><small>Số lượng {item.quantity} · Đơn giá {formatAdminMoney(item.unitPrice)}</small></div>
                  <strong className="adm-item-amount">{formatAdminMoney(item.lineTotal)}</strong>
                </li>
              ))}
            </ul>
          </section>
          <section className="adm-card">
            <h2>Thông tin giao hàng</h2>
            <dl className="adm-facts">
              <div><dt>Người nhận</dt><dd>{recipientName}</dd></div>
              <div><dt>Điện thoại</dt><dd>{phone}</dd></div>
              <div><dt>Địa chỉ</dt><dd>{addressLine}</dd></div>
              {order.note && <div><dt>Ghi chú</dt><dd>{order.note}</dd></div>}
            </dl>
          </section>
          <section className="adm-card">
            <h2>Lịch sử xử lý</h2>
            <ol className="adm-timeline">
              {[...order.history].reverse().map(({ status, at }, index) => (
                <li key={`${status}-${at}`} aria-current={index === 0 ? 'step' : undefined}>
                  <AdminBadge item={orderStatuses[status]} />
                  <time dateTime={at}>{formatAdminDateTime(at)}</time>
                </li>
              ))}
            </ol>
          </section>
        </div>
        <aside className="adm-card">
          <h2>Trạng thái và thanh toán</h2>
          <dl className="adm-facts">
            <div><dt>Trạng thái đơn</dt><dd><AdminBadge item={orderStatuses[order.orderStatus]} /></dd></div>
            <div><dt>Phương thức</dt><dd>{paymentMethods[order.paymentMethod]}</dd></div>
            <div><dt>Thanh toán</dt><dd><AdminBadge item={paymentStatuses[order.paymentStatus]} /></dd></div>
            {order.paidAt && <div><dt>Thời điểm thu tiền</dt><dd><time dateTime={order.paidAt}>{formatAdminDateTime(order.paidAt)}</time></dd></div>}
          </dl>
          <dl className="adm-totals">
            <div><dt>Tạm tính</dt><dd>{formatAdminMoney(order.subtotal)}</dd></div>
            <div><dt>Phí giao hàng</dt><dd>{order.shippingFee ? formatAdminMoney(order.shippingFee) : 'Miễn phí'}</dd></div>
            {order.discountAmount > 0 && <div><dt>Giảm giá ({order.couponCode})</dt><dd>{formatAdminMoney(-order.discountAmount)}</dd></div>}
            <div className="adm-total"><dt>Tổng thanh toán</dt><dd>{formatAdminMoney(order.totalAmount)}</dd></div>
          </dl>
          <OrderStatusForm key={`${orderId}:${order.orderStatus}`} order={order} onUpdate={onUpdate} />
          {outcome?.error && <p className="adm-message adm-message-error" role="alert">{outcome.error}</p>}
          {outcome?.message && <p className="adm-message adm-message-success" role="status">{outcome.message}</p>}
        </aside>
      </div>
    </>
  )
}
