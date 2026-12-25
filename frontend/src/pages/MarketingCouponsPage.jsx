import { Pencil, Plus, Tag, Trash2 } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { AdminBadge, AdminPageHeading } from '../components/AdminOrdersLayout'
import AdminQueryNotice from '../components/AdminQueryNotice'
import MarketingCouponForm from '../components/MarketingCouponForm'
import { formatAdminDateTime, formatAdminMoney } from '../data/adminOrders'
import { couponPeriod, initialCouponFilters } from '../data/marketingCoupons'
import { useAdminQuery } from '../services/adminOrders'
import { adminCouponPath, couponRequestError, deleteCoupon, updateCouponStatus } from '../services/marketingCoupons'
import '../components/MarketingCoupons.css'

const integer = new Intl.NumberFormat('vi-VN')

function couponListQuery(filters, page) {
  const query = new URLSearchParams({ page: String(page), pageSize: '20' })
  if (filters.search) query.set('search', filters.search)
  if (filters.status) query.set('isActive', String(filters.status === 'active'))
  if (filters.expiry) query.set('validity', filters.expiry)
  return query.toString()
}

function CouponRow({ coupon, period, disabled, onEdit, onToggle, onDelete }) {
  const { code, discountType, discountValue, usedCount, usageLimit, isActive } = coupon
  return (
    <tr>
      <td data-label="Mã giảm giá">
        <strong className="adm-table-id mkt-code">{code}</strong>
        {coupon.description && <small>{coupon.description}</small>}
      </td>
      <td data-label="Mức giảm">
        <strong>{discountType === 'percent' ? discountValue + '%' : formatAdminMoney(discountValue)}</strong>
        {discountType === 'percent' && coupon.maxDiscountAmount !== null && <small>Tối đa {formatAdminMoney(coupon.maxDiscountAmount)}</small>}
        <small>Đơn từ {formatAdminMoney(coupon.minOrderAmount)}</small>
      </td>
      <td data-label="Thời gian áp dụng">
        <time dateTime={coupon.startsAt}>Từ {formatAdminDateTime(coupon.startsAt)}</time>
        <time dateTime={coupon.endsAt}>Đến {formatAdminDateTime(coupon.endsAt)}</time>
      </td>
      <td data-label="Lượt sử dụng">
        {integer.format(usedCount)}{usageLimit !== null ? ' / ' + integer.format(usageLimit) : <small>Không giới hạn</small>}
      </td>
      <td data-label="Trạng thái">
        <div className="mkt-badges">
          <AdminBadge item={isActive ? { label: 'Đang bật', tone: 'green' } : { label: 'Đang tắt', tone: 'gray' }} />
          <AdminBadge item={period} />
        </div>
      </td>
      <td className="adm-table-action" data-label="Thao tác">
        <div className="mkt-row-actions">
          <button className="adm-button adm-button-outline" type="button" disabled={disabled} onClick={(event) => onEdit(coupon, event.currentTarget)} aria-label={'Sửa ' + code}>
            <Pencil size={14} aria-hidden="true" /> Sửa
          </button>
          <button className="adm-button adm-button-outline" type="button" disabled={disabled} onClick={() => onToggle(coupon)} aria-label={(isActive ? 'Tắt ' : 'Bật ') + code}>
            {isActive ? 'Tắt' : 'Bật'}
          </button>
          <button className="adm-button adm-button-outline" type="button" disabled={disabled} onClick={(event) => onDelete(coupon, event.currentTarget)} aria-label={'Xóa ' + code}>
            <Trash2 size={14} aria-hidden="true" /> Xóa
          </button>
        </div>
      </td>
    </tr>
  )
}

export default function MarketingCouponsPage() {
  const [filters, setFilters] = useState(initialCouponFilters)
  const [applied, setApplied] = useState(initialCouponFilters)
  const [page, setPage] = useState(1)
  const [editor, setEditor] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState('')
  const [actionError, setActionError] = useState('')
  const [now, setNow] = useState(Date.now)
  const inFlight = useRef(false)
  const focusReturn = useRef(null)
  const heading = useRef(null)
  const { data, error, reload } = useAdminQuery(adminCouponPath, couponListQuery(applied, page))
  const validPage = Array.isArray(data?.items) && Number.isSafeInteger(data.totalCount) &&
    data.totalCount >= 0 && Number.isSafeInteger(data.pageSize) && data.pageSize > 0
  const lastPage = validPage ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : null
  const loading = data === undefined && !error
  const locked = busy || Boolean(editor || deleteTarget)

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 30000)
    return () => window.clearInterval(timer)
  }, [])

  if (lastPage !== null && page > lastPage) setPage(lastPage)

  function clearFeedback() {
    setNotice('')
    setActionError('')
  }

  function applyFilters(nextFilters) {
    clearFeedback()
    const next = { ...nextFilters, search: nextFilters.search.trim() }
    if (couponListQuery(next, 1) === couponListQuery(applied, page)) reload()
    setApplied(next)
    setPage(1)
  }

  function restoreFocus() {
    window.requestAnimationFrame(() => {
      if (focusReturn.current?.isConnected && !focusReturn.current.disabled) focusReturn.current.focus()
      else heading.current?.focus()
    })
  }

  function openEditor(coupon, trigger) {
    focusReturn.current = trigger
    clearFeedback()
    setEditor({ coupon })
  }

  function openDelete(coupon, trigger) {
    focusReturn.current = trigger
    clearFeedback()
    setDeleteTarget(coupon)
  }

  function closeEditor(saved) {
    if (saved) {
      if (editor.coupon) reload()
      else {
        const next = { ...initialCouponFilters, search: saved.code }
        setFilters(next)
        applyFilters(next)
      }
      setNotice('Đã lưu mã ' + saved.code + '.')
    }
    setEditor(null)
    restoreFocus()
  }

  async function mutate(coupon, deleting = false) {
    if (inFlight.current) return
    inFlight.current = true
    setBusy(true)
    clearFeedback()
    try {
      if (deleting) {
        await deleteCoupon(coupon.id)
        setDeleteTarget(null)
        setNotice('Đã xóa mã ' + coupon.code + '.')
        restoreFocus()
      } else {
        await updateCouponStatus(coupon.id, !coupon.isActive)
        setNotice((coupon.isActive ? 'Đã tắt mã ' : 'Đã bật mã ') + coupon.code + '.')
      }
      reload()
    } catch (error) {
      setActionError(couponRequestError(error, 'Chưa cập nhật được mã giảm giá. Vui lòng thử lại.'))
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  return (
    <div className="mkt-pages">
      <AdminPageHeading
        title="Quản lý mã giảm giá"
        description="Thiết lập mức giảm, thời gian áp dụng và giới hạn lượt sử dụng."
        action={<button className="adm-button" type="button" disabled={locked || !validPage} onClick={(event) => openEditor(null, event.currentTarget)}>
          <Plus size={17} aria-hidden="true" /> Tạo mã giảm giá
        </button>}
      />
      {editor && <MarketingCouponForm coupon={editor.coupon} onCancel={() => closeEditor()} onSaved={closeEditor} />}
      {notice && <p className="adm-message adm-message-success mkt-notice" role="status">{notice}</p>}
      {deleteTarget && (
        <section className="adm-card mkt-editor" aria-labelledby="mkt-delete-heading">
          <h2 id="mkt-delete-heading">Xóa mã {deleteTarget.code}?</h2>
          <p className="adm-muted">Xóa mã khỏi danh sách quản lý. Hệ thống sẽ từ chối nếu mã đã được dùng trong đơn hàng.</p>
          <div className="mkt-form-actions">
            <button className="adm-button adm-button-outline" type="button" disabled={busy} onClick={() => { setDeleteTarget(null); clearFeedback(); restoreFocus() }}>Hủy</button>
            <button className="adm-button adm-button-danger" type="button" disabled={busy} onClick={() => mutate(deleteTarget, true)}>
              {busy ? 'Đang xóa…' : 'Xác nhận xóa'}
            </button>
          </div>
        </section>
      )}
      {actionError && <p className="adm-message adm-message-error mkt-notice" role="alert">{actionError}</p>}

      <form className="adm-card adm-filter mkt-coupon-filters" aria-label="Bộ lọc mã giảm giá" onSubmit={(event) => { event.preventDefault(); applyFilters(filters) }}>
        <div><label htmlFor="mkt-coupon-search">Tìm mã</label><input type="search" id="mkt-coupon-search" disabled={locked} maxLength={50} value={filters.search} onChange={(event) => setFilters({ ...filters, search: event.target.value })} /></div>
        <div>
          <label htmlFor="mkt-coupon-status">Trạng thái</label>
          <select id="mkt-coupon-status" disabled={locked} value={filters.status} onChange={(event) => setFilters({ ...filters, status: event.target.value })}>
            <option value="">Tất cả</option><option value="active">Đang bật</option><option value="inactive">Đang tắt</option>
          </select>
        </div>
        <div>
          <label htmlFor="mkt-coupon-expiry">Hiệu lực</label>
          <select id="mkt-coupon-expiry" disabled={locked} value={filters.expiry} onChange={(event) => setFilters({ ...filters, expiry: event.target.value })}>
            <option value="">Tất cả</option><option value="upcoming">Chưa bắt đầu</option><option value="active">Trong hạn</option><option value="expired">Hết hạn</option>
          </select>
        </div>
        <div className="adm-filter-actions">
          <button className="adm-button" type="submit" disabled={locked}>Áp dụng bộ lọc</button>
          <button className="adm-button adm-button-outline" type="button" disabled={locked} onClick={() => { setFilters(initialCouponFilters); applyFilters(initialCouponFilters) }}>Xóa bộ lọc</button>
        </div>
      </form>

      <section className="adm-card" aria-labelledby="mkt-coupon-list" aria-busy={loading || busy}>
        <div className="adm-card-heading">
          <h2 id="mkt-coupon-list" ref={heading} tabIndex={-1}>Danh sách mã</h2>
          {validPage && <span className="adm-muted" aria-live="polite">{integer.format(data.totalCount)} mã giảm giá</span>}
        </div>
        {validPage && data.items.length > 0 && (
          <table className="adm-orders-table mkt-coupon-table" aria-labelledby="mkt-coupon-list">
            <thead>
              <tr>{['Mã giảm giá', 'Mức giảm', 'Thời gian áp dụng', 'Lượt sử dụng', 'Trạng thái', 'Thao tác'].map((label) => <th key={label} scope="col">{label}</th>)}</tr>
            </thead>
            <tbody>
              {data.items.map((coupon) => (
                <CouponRow key={coupon.id} coupon={coupon} period={couponPeriod(coupon, now)} disabled={locked} onEdit={openEditor} onToggle={mutate} onDelete={openDelete} />
              ))}
            </tbody>
          </table>
        )}
        {validPage && data.items.length === 0 && page <= lastPage && (
          <div className="adm-empty">
            <Tag size={22} aria-hidden="true" />
            <h3>Không tìm thấy mã giảm giá</h3>
            <p>Thử đổi bộ lọc hoặc tìm theo mã khác.</p>
          </div>
        )}
        {validPage && lastPage > 1 && (
          <div className="adm-pagination">
            <span>Trang {page} / {lastPage}</span>
            <nav aria-label="Phân trang mã giảm giá">
              <button className="adm-button adm-button-outline" type="button" disabled={locked || page <= 1} onClick={() => { clearFeedback(); setPage(page - 1) }}>Trang trước</button>
              <button className="adm-button adm-button-outline" type="button" disabled={locked || page >= lastPage} onClick={() => { clearFeedback(); setPage(page + 1) }}>Trang sau</button>
            </nav>
          </div>
        )}
        {!validPage && (
          data !== undefined
            ? <><p className="adm-message adm-message-error" role="alert">Dữ liệu danh sách mã giảm giá chưa đúng định dạng.</p><button className="adm-button adm-button-outline mkt-retry" type="button" onClick={reload}>Thử tải lại</button></>
            : <AdminQueryNotice error={error} onRetry={reload} loadingLabel="Đang tải danh sách mã giảm giá…" />
        )}
      </section>
    </div>
  )
}
