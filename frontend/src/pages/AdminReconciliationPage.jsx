import { ArrowLeft, ChevronLeft, ChevronRight, RefreshCw } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link, Navigate, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { apiClient, getAccessToken, useAccessToken } from '../api/client'
import { AdminBadge, AdminPageHeading } from '../components/AdminOrdersLayout'
import { formatAdminDateTime, formatAdminMoney } from '../data/adminOrders'
import {
  readReconciliationFilters,
  reconciliationApiQuery,
  reconciliationCaseEndpoint,
  reconciliationErrorMessage,
  reconciliationKinds,
  reconciliationPageSize,
  reconciliationPath,
  reconciliationPaymentStatuses,
  reconciliationResolutionPayload,
  reconciliationSearch,
  reconciliationStatuses,
  resolutionNoteLimit,
  validReconciliationId,
} from '../data/adminReconciliation'
import { useAdminQuery } from '../services/adminOrders'
import './AdminReconciliation.css'

function CaseStatus({ value }) {
  return <AdminBadge item={reconciliationStatuses[value] ?? { label: 'Chưa rõ', tone: 'gray' }} />
}

function DateLabel({ value }) {
  if (!value || !Number.isFinite(Date.parse(value))) return '—'
  return <time dateTime={value}>{formatAdminDateTime(value)}</time>
}

function MoneyLabel({ value }) {
  return Number.isFinite(value) ? formatAdminMoney(value) : '—'
}

function CaseNotice({ error, action, retry }) {
  const { pathname, search } = useLocation()
  if (!error) return <p className="adm-card" role="status">Đang tải hồ sơ đối soát…</p>
  const status = error.response?.status
  return (
    <section className="adm-card">
      <p className="adm-message adm-message-error" role="alert">{reconciliationErrorMessage(error, action)}</p>
      {status === 401 ? (
        <Link className="adm-button adm-button-outline" to="/login" state={{ adminReturnTo: pathname + search }}>Đăng nhập lại</Link>
      ) : status !== 403 && !(status === 404 && action === 'detail') ? (
        <button className="adm-button adm-button-outline" type="button" onClick={retry}>Thử tải lại</button>
      ) : null}
    </section>
  )
}

function ReconciliationList() {
  const [params, setParams] = useSearchParams()
  const filters = readReconciliationFilters(params)
  const { kind, status, page } = filters
  const { data, error, reload, refreshing } = useAdminQuery(reconciliationKinds[kind].endpoint, reconciliationApiQuery(filters))
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / reconciliationPageSize)) : 1
  const updateStatus = (nextStatus) => setParams(reconciliationSearch({ ...filters, status: nextStatus, page: 1 }))
  const listSearch = reconciliationSearch(filters)

  if (data && page > lastPage) return <Navigate replace to={reconciliationPath + reconciliationSearch({ ...filters, page: lastPage })} />

  return (
    <div className="reconciliation-page">
      <AdminPageHeading
        title="Đối soát thanh toán"
        description="Kiểm tra khoản thanh toán trùng và giao dịch phát sinh sau khi đơn đã hủy."
        action={(
          <button className="adm-button adm-button-outline" type="button" disabled={!data || refreshing} onClick={reload}>
            <RefreshCw size={16} aria-hidden="true" /> Tải lại
          </button>
        )}
      />
      <section className="adm-card reconciliation-filters" aria-label="Bộ lọc hồ sơ đối soát">
        <nav className="reconciliation-types" aria-label="Loại hồ sơ">
          {Object.entries(reconciliationKinds).map(([value, item]) => (
            <Link
              key={value}
              to={reconciliationPath + reconciliationSearch({ kind: value, status, page: 1 })}
              aria-current={kind === value ? 'page' : undefined}
              className={kind === value ? 'adm-button' : 'adm-button adm-button-outline'}
            >
              {item.label}
            </Link>
          ))}
        </nav>
        <label className="reconciliation-state-filter">
          Trạng thái
          <select value={status} onChange={(event) => updateStatus(event.target.value)}>
            <option value="pendingReview">Chờ xử lý</option>
            <option value="resolved">Đã xử lý</option>
            <option value="all">Tất cả trạng thái</option>
          </select>
        </label>
      </section>
      {!data ? <CaseNotice error={error} action="list" retry={reload} /> : (
        <section className="adm-card reconciliation-results" aria-labelledby="reconciliation-list-title" aria-busy={refreshing || undefined}>
          <div className="reconciliation-list-heading">
            <h2 id="reconciliation-list-title">{reconciliationKinds[kind].label}</h2>
            <span className="adm-muted" aria-live="polite">{data.totalCount} hồ sơ</span>
          </div>
          {data.items.length === 0 ? <p className="adm-muted">Không có hồ sơ phù hợp với bộ lọc.</p> : (
            <div className="reconciliation-table-wrap">
              <table className="adm-orders-table">
                <thead>
                  <tr>
                    <th scope="col">Hồ sơ</th>
                    <th scope="col">Mã đơn</th>
                    <th scope="col">Số tiền cần đối soát</th>
                    <th scope="col">Ngày ghi nhận</th>
                    <th scope="col">Trạng thái</th>
                    <th scope="col">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((item) => (
                    <tr key={item.id}>
                      <td data-label="Hồ sơ"><strong>#{item.id}</strong></td>
                      <td data-label="Mã đơn">{item.orderNumber}</td>
                      <td data-label="Số tiền cần đối soát"><MoneyLabel value={(kind === 'duplicate' ? item.duplicatePayment : item.payment)?.amount} /></td>
                      <td data-label="Ngày ghi nhận"><DateLabel value={item.createdAt} /></td>
                      <td data-label="Trạng thái"><CaseStatus value={item.status} /></td>
                      <td data-label="Thao tác">
                        <Link className="adm-button adm-button-outline" to={reconciliationPath + '/' + kind + '/' + item.id + listSearch} aria-label={'Xem hồ sơ #' + item.id}>
                          Chi tiết
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {lastPage > 1 && (
            <nav className="reconciliation-pagination" aria-label="Phân trang hồ sơ">
              {page > 1 && (
                <Link className="adm-button adm-button-outline" to={reconciliationPath + reconciliationSearch({ ...filters, page: page - 1 })}>
                  <ChevronLeft size={16} aria-hidden="true" /> Trang trước
                </Link>
              )}
              <span className="adm-muted">Trang {page}/{lastPage}</span>
              {page < lastPage && (
                <Link className="adm-button adm-button-outline" to={reconciliationPath + reconciliationSearch({ ...filters, page: page + 1 })}>
                  Trang sau <ChevronRight size={16} aria-hidden="true" />
                </Link>
              )}
            </nav>
          )}
        </section>
      )}
    </div>
  )
}

function PaymentCard({ title, payment }) {
  return (
    <section className="adm-card reconciliation-payment">
      <h2>{title}</h2>
      <dl className="adm-facts">
        <div><dt>Nhà cung cấp</dt><dd>{payment.provider?.toLowerCase() === 'vnpay' ? 'VNPay' : payment.provider || '—'}</dd></div>
        <div><dt>Trạng thái giao dịch</dt><dd><AdminBadge item={reconciliationPaymentStatuses[payment.status] ?? { label: 'Chưa rõ', tone: 'gray' }} /></dd></div>
        <div><dt>Số tiền</dt><dd><strong><MoneyLabel value={payment.amount} /></strong></dd></div>
        <div><dt>Mã tham chiếu</dt><dd>{payment.txnRef || '—'}</dd></div>
        <div><dt>Mã giao dịch nhà cung cấp</dt><dd>{payment.providerTransactionNo || '—'}</dd></div>
        <div><dt>Ngày tạo</dt><dd><DateLabel value={payment.createdAt} /></dd></div>
        <div><dt>Ngày ghi nhận thanh toán</dt><dd><DateLabel value={payment.paidAt} /></dd></div>
      </dl>
    </section>
  )
}

function ReconciliationDetail({ token, kind, caseId }) {
  const [params] = useSearchParams()
  const endpoint = reconciliationCaseEndpoint(kind, caseId)
  const { data, error, reload, refreshing } = useAdminQuery(endpoint)
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState(null)
  const [recorded, setRecorded] = useState(false)
  const submitRequest = useRef(null)
  const input = useRef(null)
  const backTo = reconciliationPath + reconciliationSearch({ ...readReconciliationFilters(params), kind })
  const back = <Link to={backTo} className="adm-button adm-button-outline"><ArrowLeft size={17} aria-hidden="true" /> Về danh sách</Link>

  useEffect(() => () => submitRequest.current?.abort(), [])

  async function submitResolution(event) {
    event.preventDefault()
    if (submitRequest.current || recorded || refreshing || data?.status !== 'pendingReview') return
    const payload = reconciliationResolutionPayload(note)
    if (!payload) {
      setNotice({ error: 'Nhập ghi chú xử lý từ 1 đến 2000 ký tự.' })
      input.current?.focus()
      return
    }

    const controller = new AbortController()
    submitRequest.current = controller
    setBusy(true)
    setNotice(null)
    try {
      await apiClient.post(endpoint + '/resolve', payload, { signal: controller.signal, timeout: 15000 })
      if (controller.signal.aborted || getAccessToken() !== token) return
      setRecorded(true)
      setNotice({ success: 'Đã ghi nhận xử lý hồ sơ.' })
      reload()
    } catch (requestError) {
      if (controller.signal.aborted || getAccessToken() !== token) return
      const { status, data: problem } = requestError.response ?? {}
      setNotice({ error: reconciliationErrorMessage(requestError, 'resolve') })
      if (problem?.code === 'RECONCILIATION_ALREADY_RESOLVED') setRecorded(true)
      if (!status || status >= 500 || [401, 403, 404, 409].includes(status)) reload()
    } finally {
      submitRequest.current = null
      if (!controller.signal.aborted && getAccessToken() === token) setBusy(false)
    }
  }

  const displayStatus = recorded && notice?.success ? 'resolved' : data?.status

  return (
    <div className="reconciliation-page">
      <AdminPageHeading
        title={endpoint ? 'Hồ sơ đối soát #' + caseId : 'Không tìm thấy hồ sơ đối soát'}
        description={endpoint ? reconciliationKinds[kind].label : undefined}
        action={back}
      />
      {notice && (
        <p className={'adm-message ' + (notice.error ? 'adm-message-error' : 'adm-message-success')} role={notice.error ? 'alert' : 'status'}>
          {notice.error ?? notice.success}
        </p>
      )}
      {endpoint && (!data ? <CaseNotice error={error} action="detail" retry={reload} /> : (
        <>
          <section className="adm-card reconciliation-summary" aria-label="Thông tin hồ sơ">
            <div>
              <span className="adm-muted">Đơn hàng</span>
              {validReconciliationId(data.orderId) ? (
                <Link to={'/admin/orders/' + data.orderId}>{data.orderNumber}</Link>
              ) : <strong>{data.orderNumber}</strong>}
            </div>
            <div><span className="adm-muted">Ngày ghi nhận</span><DateLabel value={data.createdAt} /></div>
            <div><span className="adm-muted">Trạng thái hồ sơ</span><CaseStatus value={displayStatus} /></div>
          </section>
          <div className="reconciliation-payments">
            {kind === 'duplicate' ? (
              <>
                <PaymentCard title="Thanh toán chính" payment={data.primaryPayment} />
                <PaymentCard title="Khoản thanh toán trùng" payment={data.duplicatePayment} />
              </>
            ) : <PaymentCard title="Thanh toán đến sau khi đơn đã hủy" payment={data.payment} />}
          </div>
          {data.status === 'resolved' ? (
            <section className="adm-card reconciliation-resolution">
              <h2>Kết quả xử lý</h2>
              <dl className="adm-facts">
                <div><dt>Thời điểm xử lý</dt><dd><DateLabel value={data.resolvedAt} /></dd></div>
                <div><dt>Mã quản trị viên xử lý</dt><dd>{data.resolvedByUserId || '—'}</dd></div>
                <div className="reconciliation-note"><dt>Ghi chú xử lý</dt><dd>{data.resolutionNote || '—'}</dd></div>
              </dl>
            </section>
          ) : recorded ? (
            <section className="adm-card">
              <p role="status">Hãy tải lại để xem ghi chú và thông tin xử lý từ máy chủ.</p>
              <button className="adm-button adm-button-outline" type="button" disabled={refreshing} onClick={reload}>Tải lại hồ sơ</button>
            </section>
          ) : data.status === 'pendingReview' && (
            <form className="adm-card reconciliation-resolution" onSubmit={submitResolution} aria-busy={busy || undefined}>
              <h2>Ghi nhận xử lý</h2>
              <p id="reconciliation-note-help" className="adm-muted">Ghi kết quả sau khi kiểm tra giao dịch. Thao tác này chỉ cập nhật hồ sơ đối soát và không hoàn tiền hoặc đổi trạng thái đơn hàng.</p>
              <label htmlFor="reconciliation-note">Ghi chú xử lý</label>
              <textarea
                id="reconciliation-note"
                ref={input}
                required
                rows={4}
                maxLength={resolutionNoteLimit}
                aria-describedby="reconciliation-note-help reconciliation-note-count"
                value={note}
                onChange={(event) => setNote(event.target.value)}
                disabled={busy || refreshing}
              />
              <span className="adm-muted" id="reconciliation-note-count">{note.length}/{resolutionNoteLimit} ký tự</span>
              <div><button className="adm-button" type="submit" disabled={busy || refreshing || !note.trim()}>{busy ? 'Đang lưu…' : 'Đánh dấu đã xử lý'}</button></div>
            </form>
          )}
        </>
      ))}
    </div>
  )
}

export function AdminReconciliationListPage() {
  const token = useAccessToken()
  return <ReconciliationList key={token} />
}

export function AdminReconciliationDetailPage() {
  const { kind, caseId } = useParams()
  const token = useAccessToken()
  return <ReconciliationDetail key={JSON.stringify([token, kind, caseId])} token={token} kind={kind} caseId={caseId} />
}
