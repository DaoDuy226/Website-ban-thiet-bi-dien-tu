import { BarController, BarElement, CategoryScale, Chart, LinearScale, Tooltip } from 'chart.js'
import { BadgePercent, Banknote, ShoppingBag, Zap } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { AdminPageHeading } from '../components/AdminOrdersLayout'
import AdminQueryNotice from '../components/AdminQueryNotice'
import { addCalendarDays, formatAdminMoney, vietnamDate } from '../data/adminOrders'
import { isCalendarDate } from '../data/marketingCoupons'
import { useAdminQuery } from '../services/adminOrders'
import { THEME_CHANGE_EVENT } from '../utils/theme'
import '../components/MarketingCoupons.css'

Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip)

const integer = new Intl.NumberFormat('vi-VN')
const shortAmount = new Intl.NumberFormat('vi-VN', { notation: 'compact', maximumFractionDigits: 1 })
const fullDay = (date) => date.split('-').reverse().join('/')
const statsPath = '/admin/promotions/stats'
const couponColumns = [
  { field: 'code', label: 'Mã giảm giá', format: String },
  { field: 'orderCount', label: 'Số đơn sử dụng', format: integer.format },
  { field: 'totalDiscount', label: 'Tổng tiền giảm', format: formatAdminMoney },
  { field: 'revenue', label: 'Doanh thu đơn có mã', format: formatAdminMoney },
]
const flashColumns = [
  { field: 'name', label: 'Đợt Flash Sale', format: String },
  { field: 'quantitySold', label: 'Số lượng đã bán', format: integer.format },
  { field: 'revenue', label: 'Doanh thu', format: formatAdminMoney },
]

function initialRange() {
  const to = vietnamDate()
  return { from: addCalendarDays(to, -6), to }
}

function validRows(rows, columns) {
  return Array.isArray(rows) && rows.every((row) => row &&
    typeof row[columns[0].field] === 'string' &&
    columns.slice(1).every(({ field }) => Number.isSafeInteger(row[field]) && row[field] >= 0),
  )
}

function Metric({ icon: Icon, label, value }) {
  return (
    <article className="adm-card adm-metric">
      <span className="adm-metric-icon"><Icon size={19} aria-hidden="true" /></span>
      <h2>{label}</h2>
      <strong>{value}</strong>
    </article>
  )
}

function RevenueChart({ coupons, flashSales }) {
  const canvas = useRef(null)
  const [dark, setDark] = useState(() => document.documentElement.dataset.theme === 'dark')

  useEffect(() => {
    const onThemeChange = (event) => setDark(event.detail.theme === 'dark')
    window.addEventListener(THEME_CHANGE_EVENT, onThemeChange)
    return () => window.removeEventListener(THEME_CHANGE_EVENT, onThemeChange)
  }, [])
  const hasRevenue = [...coupons, ...flashSales].some(({ revenue }) => revenue > 0)

  useEffect(() => {
    if (!hasRevenue) return
    const rows = [
      ...coupons.map(({ code, revenue }) => ({ label: code, revenue, color: '#2563eb', type: 'Mã giảm giá' })),
      ...flashSales.map(({ name, revenue }) => ({ label: name, revenue, color: '#0f766e', type: 'Flash Sale' })),
    ].filter(({ revenue }) => revenue > 0).sort((a, b) => b.revenue - a.revenue).slice(0, 8)
    const axisColor = dark ? '#b6c8e2' : '#526179'
    const gridColor = dark ? '#304057' : '#e9eef6'
    const chart = new Chart(canvas.current, {
      type: 'bar',
      data: {
        labels: rows.map(({ label }) => label),
        datasets: [{
          data: rows.map(({ revenue }) => revenue),
          backgroundColor: rows.map(({ color }) => color),
          borderRadius: 6,
          maxBarThickness: 40,
        }],
      },
      options: {
        animation: false,
        responsive: true,
        maintainAspectRatio: false,
        scales: {
          x: {
            grid: { display: false },
            ticks: {
              color: axisColor,
              maxRotation: 0,
              callback: (index) => {
                const label = rows[index].label
                return label.length > 12 ? label.slice(0, 11) + '…' : label
              },
            },
          },
          y: {
            beginAtZero: true,
            grid: { color: gridColor },
            ticks: { color: axisColor, callback: (value) => shortAmount.format(value) },
          },
        },
        plugins: {
          tooltip: {
            callbacks: {
              label: ({ dataIndex, parsed }) => rows[dataIndex].type + ' · ' + formatAdminMoney(parsed.y),
            },
          },
        },
      },
    })
    return () => chart.destroy()
  }, [coupons, flashSales, hasRevenue, dark])

  return (
    <section className="adm-card mkt-report-card" aria-labelledby="mkt-chart-heading">
      <div className="adm-card-heading">
        <h2 id="mkt-chart-heading">Doanh thu theo chương trình</h2>
        {hasRevenue && <span className="adm-muted">Tối đa 8 chương trình có doanh thu cao nhất</span>}
      </div>
      {hasRevenue ? (
        <>
          <div className="mkt-chart-legend">
            <span><i aria-hidden="true" /> Mã giảm giá</span>
            <span><i aria-hidden="true" /> Flash Sale</span>
          </div>
          <div className="adm-revenue-chart">
            <canvas ref={canvas} role="img" aria-label="Biểu đồ cột doanh thu theo chương trình, đơn vị đồng Việt Nam">
              Xem các bảng số liệu bên dưới.
            </canvas>
          </div>
        </>
      ) : <p className="adm-muted">Chưa ghi nhận doanh thu khuyến mãi trong kỳ này.</p>}
    </section>
  )
}

function PromotionTable({ headingId, title, rows, columns }) {
  return (
    <section className="adm-card mkt-report-card" aria-labelledby={headingId}>
      <div className="adm-card-heading"><h2 id={headingId}>{title}</h2></div>
      {rows.length ? (
        <table className="adm-orders-table mkt-report-table" aria-labelledby={headingId}>
          <thead><tr>{columns.map(({ field, label }) => <th key={field} scope="col">{label}</th>)}</tr></thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.flashSaleId ?? row.code}>
                {columns.map(({ field, label, format }) => (
                  <td key={field} data-label={label}>{format(row[field])}</td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p className="adm-muted">Không có số liệu trong kỳ này.</p>}
    </section>
  )
}

function Report({ stats }) {
  const sum = (rows, field) => rows.reduce((total, row) => total + row[field], 0)
  return (
    <>
      <div className="adm-metrics mkt-metrics">
        <Metric icon={ShoppingBag} label="Đơn dùng mã" value={integer.format(sum(stats.coupons, 'orderCount'))} />
        <Metric icon={BadgePercent} label="Tổng tiền giảm" value={formatAdminMoney(sum(stats.coupons, 'totalDiscount'))} />
        <Metric icon={Banknote} label="Doanh thu đơn có mã" value={formatAdminMoney(sum(stats.coupons, 'revenue'))} />
        <Metric icon={Zap} label="Sản phẩm bán qua Flash Sale" value={integer.format(sum(stats.flashSales, 'quantitySold'))} />
      </div>
      <RevenueChart coupons={stats.coupons} flashSales={stats.flashSales} />
      <PromotionTable headingId="mkt-stats-coupons" title="Theo mã giảm giá" rows={stats.coupons} columns={couponColumns} />
      <PromotionTable headingId="mkt-stats-flash" title="Theo Flash Sale" rows={stats.flashSales} columns={flashColumns} />
    </>
  )
}

export default function MarketingPromotionsPage() {
  const [applied, setApplied] = useState(initialRange)
  const [draft, setDraft] = useState(applied)
  const [error, setError] = useState('')
  // Date-only values use Vietnam calendar days. The API includes the selected end day.
  const { data: stats, error: loadError, reload } = useAdminQuery(statsPath, new URLSearchParams(applied).toString())

  function applyRange(event) {
    event.preventDefault()
    if (!isCalendarDate(draft.from) || !isCalendarDate(draft.to) || draft.from > draft.to) {
      setError('Chọn ngày bắt đầu và ngày kết thúc hợp lệ.')
      return
    }
    setError('')
    if (draft.from === applied.from && draft.to === applied.to) reload()
    else setApplied(draft)
  }

  return (
    <div className="mkt-pages">
      <AdminPageHeading title="Theo dõi khuyến mãi" description="Thống kê theo ngày tạo đơn còn hiệu lực. Doanh thu chỉ tính đơn đã thanh toán." />
      <form className="adm-card adm-filter adm-date-filter" aria-label="Khoảng thời gian báo cáo" onSubmit={applyRange} noValidate>
        <div><label htmlFor="mkt-stats-from">Từ ngày</label><input id="mkt-stats-from" type="date" value={draft.from} onChange={(event) => setDraft({ ...draft, from: event.target.value })} required /></div>
        <div><label htmlFor="mkt-stats-to">Đến ngày</label><input id="mkt-stats-to" type="date" value={draft.to} onChange={(event) => setDraft({ ...draft, to: event.target.value })} required /></div>
        <button className="adm-button" type="submit">Xem báo cáo</button>
        {error && <p className="adm-message adm-message-error" role="alert">{error}</p>}
      </form>
      <p className="adm-period" aria-live="polite">Kỳ báo cáo {fullDay(applied.from)} – {fullDay(applied.to)} · Giờ Việt Nam</p>
      {validRows(stats?.coupons, couponColumns) && validRows(stats?.flashSales, flashColumns) &&
        stats.flashSales.every(({ flashSaleId }) => Number.isSafeInteger(flashSaleId)) ? (
        <Report stats={stats} />
      ) : stats !== undefined || loadError?.response?.status === 404 ? (
        <div className="adm-card">
          <p className="adm-message adm-message-error" role="alert">API thống kê khuyến mãi chưa sẵn sàng hoặc dữ liệu trả về chưa đúng định dạng.</p>
          <button className="adm-button adm-button-outline mkt-retry" type="button" onClick={reload}>Thử tải lại</button>
        </div>
      ) : <AdminQueryNotice error={loadError} onRetry={reload} loadingLabel="Đang tải thống kê khuyến mãi…" />}
    </div>
  )
}
