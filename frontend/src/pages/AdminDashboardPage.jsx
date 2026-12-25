import { BarController, BarElement, CategoryScale, Chart, LinearScale, Tooltip } from 'chart.js'
import { ArrowRight, BadgeCheck, ChartNoAxesColumnIncreasing, ShoppingBag } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { AdminPageHeading, AdminProductThumb } from '../components/AdminOrdersLayout'
import AdminQueryNotice from '../components/AdminQueryNotice'
import { addCalendarDays, formatAdminMoney, vietnamDate } from '../data/adminOrders'
import { useAdminQuery } from '../services/adminOrders'
import { getInitialTheme, THEME_CHANGE_EVENT, THEME_STORAGE_KEY } from '../utils/theme'

Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip)

const shortAmount = new Intl.NumberFormat('vi-VN', { notation: 'compact', maximumFractionDigits: 1 })
const shortDay = (date) => `${date.slice(8, 10)}/${date.slice(5, 7)}`
const fullDay = (date) => `${shortDay(date)}/${date.slice(0, 4)}`

function initialRange() {
  const to = vietnamDate()
  return { from: addCalendarDays(to, -6), to }
}

function RevenueChart({ rows }) {
  const canvas = useRef(null)
  const [theme, setTheme] = useState(getInitialTheme)

  useEffect(() => {
    function handleThemeChange(event) {
      setTheme(event?.detail?.theme || getInitialTheme())
    }
    function handleStorage(event) {
      if (event.key === THEME_STORAGE_KEY || event.key === null) {
        setTheme(getInitialTheme())
      }
    }
    window.addEventListener(THEME_CHANGE_EVENT, handleThemeChange)
    window.addEventListener('storage', handleStorage)
    return () => {
      window.removeEventListener(THEME_CHANGE_EVENT, handleThemeChange)
      window.removeEventListener('storage', handleStorage)
    }
  }, [])

  useEffect(() => {
    const isDark = theme === 'dark'
    const tickColor = isDark ? '#94a3b8' : '#526179'
    const gridColor = isDark ? '#1e293b' : '#e9eef6'
    const barColor = isDark ? '#3b82f6' : '#2563eb'
    const barHoverColor = isDark ? '#60a5fa' : '#194bbf'
    const chart = new Chart(canvas.current, {
      type: 'bar',
      data: {
        labels: rows.map(({ date }) => shortDay(date)),
        datasets: [{
          data: rows.map(({ revenue }) => revenue),
          backgroundColor: barColor,
          hoverBackgroundColor: barHoverColor,
          borderRadius: 6,
          maxBarThickness: 39,
        }],
      },
      options: {
        animation: false,
        responsive: true,
        maintainAspectRatio: false,
        interaction: { mode: 'index', intersect: false },
        scales: {
          x: { grid: { display: false }, ticks: { color: tickColor, maxTicksLimit: 9, maxRotation: 0 } },
          y: {
            beginAtZero: true,
            suggestedMax: 1000000,
            grid: { color: gridColor },
            ticks: { color: tickColor, callback: (value) => shortAmount.format(value) },
          },
        },
        plugins: { tooltip: { callbacks: { label: ({ parsed }) => formatAdminMoney(parsed.y) } } },
      },
    })
    return () => chart.destroy()
  }, [rows, theme])

  return (
    <>
      <div className="adm-revenue-chart">
        <canvas ref={canvas} role="img" aria-label="Biểu đồ cột doanh thu theo ngày, đơn vị đồng Việt Nam">
          Xem bảng doanh thu theo ngày bên dưới.
        </canvas>
      </div>
      <details className="adm-chart-data">
        <summary>Xem số liệu theo ngày</summary>
        <table>
          <thead><tr><th scope="col">Ngày</th><th scope="col">Doanh thu</th></tr></thead>
          <tbody>
            {rows.map(({ date, revenue }) => (
              <tr key={date}><th scope="row"><time dateTime={date}>{fullDay(date)}</time></th><td>{formatAdminMoney(revenue)}</td></tr>
            ))}
          </tbody>
        </table>
      </details>
    </>
  )
}

function Metric({ icon: Icon, label, value, note }) {
  return (
    <article className="adm-card adm-metric">
      <span className="adm-metric-icon"><Icon size={19} aria-hidden="true" /></span>
      <h2>{label}</h2>
      <strong>{value}</strong>
      <p>{note}</p>
    </article>
  )
}

export default function AdminDashboardPage() {
  const [applied, setApplied] = useState(initialRange)
  const [draft, setDraft] = useState(applied)
  const [error, setError] = useState('')
  const query = new URLSearchParams({ from: applied.from, to: applied.to, top: '5' })
  const { data: summary, error: loadError, reload } = useAdminQuery('/admin/dashboard', query.toString())
  const largestQuantity = summary?.topProducts[0]?.quantitySold ?? 1

  function applyRange(event) {
    event.preventDefault()
    if (!/^\d{4}-\d{2}-\d{2}$/.test(draft.from) || !/^\d{4}-\d{2}-\d{2}$/.test(draft.to) || draft.from > draft.to || !event.currentTarget.checkValidity()) {
      setError('Chọn ngày bắt đầu và ngày kết thúc hợp lệ.')
      return
    }
    if (draft.to > addCalendarDays(draft.from, 365)) {
      setError('Chọn khoảng báo cáo tối đa 366 ngày để xem biểu đồ theo ngày.')
      return
    }
    setError('')
    if (draft.from === applied.from && draft.to === applied.to) reload()
    else setApplied(draft)
  }

  return (
    <>
      <AdminPageHeading
        title="Tổng quan bán hàng"
        description="Doanh thu và đơn hàng theo giờ Việt Nam."
        action={<Link className="adm-button adm-button-outline" to="/admin/orders">Xem đơn hàng <ArrowRight size={17} aria-hidden="true" /></Link>}
      />
      <form className="adm-card adm-filter adm-date-filter" aria-label="Khoảng thời gian báo cáo" onSubmit={applyRange} noValidate>
        <div><label htmlFor="adm-revenue-from">Từ ngày</label><input type="date" id="adm-revenue-from" value={draft.from} onChange={(event) => setDraft({ ...draft, from: event.target.value })} required /></div>
        <div><label htmlFor="adm-revenue-to">Đến ngày</label><input type="date" id="adm-revenue-to" value={draft.to} onChange={(event) => setDraft({ ...draft, to: event.target.value })} required /></div>
        <button className="adm-button" type="submit">Xem báo cáo</button>
        {error && <p className="adm-message adm-message-error" role="alert">{error}</p>}
      </form>
      <p className="adm-period" aria-live="polite">Kỳ báo cáo {fullDay(applied.from)} – {fullDay(applied.to)}</p>
      {summary ? (
        <>
          <div className="adm-metrics">
            <Metric icon={ChartNoAxesColumnIncreasing} label="Doanh thu" value={formatAdminMoney(summary.revenue)} note="Tiền hàng sau giảm giá, chưa tính phí giao hàng" />
            <Metric icon={ShoppingBag} label="Đơn mới" value={summary.orderCount} note="Theo ngày tạo đơn" />
            <Metric icon={BadgeCheck} label="Đơn đã thanh toán" value={summary.paidOrderCount} note="Theo ngày ghi nhận thanh toán" />
          </div>
          <div className="adm-dashboard-grid">
            <section className="adm-card" aria-labelledby="adm-revenue-heading">
              <h2 id="adm-revenue-heading">Doanh thu theo ngày</h2>
              {!summary.revenue && <p className="adm-muted">Chưa ghi nhận doanh thu trong kỳ này.</p>}
              <RevenueChart rows={summary.revenueByDay} />
            </section>
            <section className="adm-card" aria-labelledby="adm-products-heading">
              <h2 id="adm-products-heading">Sản phẩm bán chạy</h2>
              {summary.topProducts.length ? (
                <ol className="adm-top-products">
                  {summary.topProducts.map((product) => (
                    <li key={product.productId}>
                      <AdminProductThumb image={product.imageUrl} />
                      <div>
                        <strong>{product.productName}</strong>
                        <span>{product.quantitySold} sản phẩm đã bán</span>
                        <progress value={product.quantitySold} max={largestQuantity} aria-label={product.productName} />
                      </div>
                    </li>
                  ))}
                </ol>
              ) : <p className="adm-muted">Chưa có sản phẩm đã thanh toán trong kỳ này.</p>}
            </section>
          </div>
        </>
      ) : (
        <AdminQueryNotice error={loadError} onRetry={reload} loadingLabel="Đang tải báo cáo…" />
      )}
    </>
  )
}
