import { Pencil, Plus, Tag } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { AdminBadge, AdminPageHeading } from '../components/AdminOrdersLayout'
import MarketingCouponForm from '../components/MarketingCouponForm'
import { formatAdminDateTime, formatAdminMoney } from '../data/adminOrders'
import { couponPeriod, initialCouponFilters } from '../data/marketingCoupons'
import { marketingCouponPreviewEnabled, readPreviewCoupons, setPreviewCouponActive } from '../services/marketingCouponPreview'

const integer = new Intl.NumberFormat('vi-VN')

function CouponRow({ coupon, period, disabled, onEdit, onToggle }) {
  const { id, code, discountType, discountValue, usedCount, usageLimit, isActive } = coupon
  return (
    <tr>
      <td data-label="Mã giảm giá">
        <strong className="adm-table-id mkt-code">{code}</strong>
        {coupon.description && <small>{coupon.description}</small>}
      </td>
      <td data-label="Mức giảm">
        <strong>{discountType === 'percent' ? discountValue + '%' : formatAdminMoney(discountValue)}</strong>
        {coupon.maxDiscountAmount !== null && <small>Tối đa {formatAdminMoney(coupon.maxDiscountAmount)}</small>}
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
          <button className="adm-button adm-button-outline" type="button" disabled={disabled} onClick={() => onToggle(id, !isActive)} aria-label={(isActive ? 'Tắt ' : 'Bật ') + code}>
            {isActive ? 'Tắt' : 'Bật'}
          </button>
        </div>
      </td>
    </tr>
  )
}

export default function MarketingCouponsPage() {
  const [filters, setFilters] = useState(initialCouponFilters)
  const [coupons, setCoupons] = useState(readPreviewCoupons)
  const [editor, setEditor] = useState(null)
  const [notice, setNotice] = useState('')
  const [now, setNow] = useState(Date.now)
  const focusReturn = useRef(null)
  const heading = useRef(null)

  useEffect(() => {
    if (!marketingCouponPreviewEnabled) return
    const timer = window.setInterval(() => setNow(Date.now()), 30000)
    return () => window.clearInterval(timer)
  }, [])

  function openEditor(coupon, trigger) {
    focusReturn.current = trigger
    setNotice('')
    setEditor({ coupon })
  }

  function closeEditor(saved) {
    if (saved) {
      setCoupons(readPreviewCoupons())
      setFilters(initialCouponFilters)
      setNotice('Đã lưu mã ' + saved.code + '.')
    }
    setEditor(null)
    window.requestAnimationFrame(() => {
      if (focusReturn.current?.isConnected) focusReturn.current.focus()
      else heading.current?.focus()
    })
  }

  function toggleCoupon(id, active) {
    const { code } = coupons.find((coupon) => coupon.id === id)
    setPreviewCouponActive(id, active)
    setCoupons(readPreviewCoupons())
    setNotice((active ? 'Đã bật mã ' : 'Đã tắt mã ') + code + '.')
  }

  const search = filters.search.trim().toLocaleUpperCase('vi-VN')
  const rows = coupons
    .map((coupon) => ({ coupon, period: couponPeriod(coupon, now) }))
    .filter(({ coupon, period }) =>
      coupon.code.toLocaleUpperCase('vi-VN').includes(search) &&
      (!filters.status || coupon.isActive === (filters.status === 'active')) &&
      (!filters.expiry || (period.label === 'Hết hạn') === (filters.expiry === 'expired')),
    )

  return (
    <div className="mkt-pages">
      <AdminPageHeading
        title="Quản lý mã giảm giá"
        description="Thiết lập mức giảm, thời gian áp dụng và giới hạn lượt sử dụng."
        action={marketingCouponPreviewEnabled && (
          <button className="adm-button" type="button" disabled={Boolean(editor)} onClick={(event) => openEditor(null, event.currentTarget)}>
            <Plus size={17} aria-hidden="true" /> Tạo mã giảm giá
          </button>
        )}
      />
      {marketingCouponPreviewEnabled ? (
        <>
          {editor && <MarketingCouponForm coupon={editor.coupon} onCancel={() => closeEditor()} onSaved={closeEditor} />}
          {notice && <p className="adm-message adm-message-success mkt-notice" role="status">{notice}</p>}
          <div className="adm-card adm-filter mkt-coupon-filters" role="group" aria-label="Bộ lọc mã giảm giá">
            <div><label htmlFor="mkt-coupon-search">Tìm mã</label><input type="search" id="mkt-coupon-search" value={filters.search} onChange={(event) => setFilters({ ...filters, search: event.target.value })} /></div>
            <div>
              <label htmlFor="mkt-coupon-status">Trạng thái</label>
              <select id="mkt-coupon-status" value={filters.status} onChange={(event) => setFilters({ ...filters, status: event.target.value })}>
                <option value="">Tất cả</option><option value="active">Đang bật</option><option value="inactive">Đang tắt</option>
              </select>
            </div>
            <div>
              <label htmlFor="mkt-coupon-expiry">Hiệu lực</label>
              <select id="mkt-coupon-expiry" value={filters.expiry} onChange={(event) => setFilters({ ...filters, expiry: event.target.value })}>
                <option value="">Tất cả</option><option value="current">Chưa hết hạn</option><option value="expired">Hết hạn</option>
              </select>
            </div>
            <button className="adm-button adm-button-outline" type="button" onClick={() => setFilters(initialCouponFilters)}>Xóa bộ lọc</button>
          </div>
          <section className="adm-card" aria-labelledby="mkt-coupon-list">
            <div className="adm-card-heading">
              <h2 id="mkt-coupon-list" ref={heading} tabIndex={-1}>Danh sách mã</h2>
              <span className="adm-muted" aria-live="polite">{rows.length} mã giảm giá</span>
            </div>
            {rows.length ? (
              <table className="adm-orders-table mkt-coupon-table" aria-labelledby="mkt-coupon-list">
                <thead>
                  <tr>{['Mã giảm giá', 'Mức giảm', 'Thời gian áp dụng', 'Lượt sử dụng', 'Trạng thái', 'Thao tác'].map((label) => <th key={label} scope="col">{label}</th>)}</tr>
                </thead>
                <tbody>
                  {rows.map(({ coupon, period }) => (
                    <CouponRow key={coupon.id} coupon={coupon} period={period} disabled={Boolean(editor)} onEdit={openEditor} onToggle={toggleCoupon} />
                  ))}
                </tbody>
              </table>
            ) : (
              <div className="adm-empty">
                <Tag size={22} aria-hidden="true" />
                <h3>Không tìm thấy mã giảm giá</h3>
                <p>Thử đổi bộ lọc hoặc tìm theo mã khác.</p>
              </div>
            )}
          </section>
        </>
      ) : (
        <section className="adm-card"><h2>Đang chờ API quản lý mã giảm giá</h2><p className="adm-muted">Danh sách và thao tác lưu sẽ được kết nối khi dịch vụ quản trị mã sẵn sàng.</p></section>
      )}
    </div>
  )
}
