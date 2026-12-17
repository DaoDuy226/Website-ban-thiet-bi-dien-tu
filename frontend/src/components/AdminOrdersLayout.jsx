import { ArrowUpRight, BarChart3, Boxes, ClipboardList, Package } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet } from 'react-router-dom'
import { adminOrdersStorageKey, readAdminOrders, updateAdminOrder } from '../data/adminOrders'
import ThemeToggleButton from './ThemeToggleButton'
import './AdminOrders.css'

export function AdminPageHeading({ title, description, action }) {
  return (
    <header className="adm-page-heading">
      <div>
        <h1>{title}</h1>
        {description && <p>{description}</p>}
      </div>
      {action}
    </header>
  )
}

export function AdminBadge({ item }) {
  return item ? <span className={`adm-badge adm-badge-${item.tone}`}>{item.label}</span> : null
}

export function AdminProductThumb({ image }) {
  const [failed, setFailed] = useState(false)
  return (
    <span className="adm-product-thumb" aria-hidden="true">
      {image && !failed ? <img src={image} alt="" onError={() => setFailed(true)} /> : <Package size={20} />}
    </span>
  )
}

export default function AdminOrdersLayout() {
  const [orders, setOrders] = useState(readAdminOrders)

  useEffect(() => {
    function onStorage(event) {
      if (event.key === adminOrdersStorageKey || event.key === null) setOrders(readAdminOrders())
    }
    window.addEventListener('storage', onStorage)
    return () => window.removeEventListener('storage', onStorage)
  }, [])

  async function changeStatus(orderId, expectedOrderStatus, nextStatus) {
    const result = await updateAdminOrder(orderId, expectedOrderStatus, nextStatus)
    setOrders(result.orders)
    return result
  }

  return (
    <div className="adm-workspace">
      <aside className="adm-sidebar">
        <Link className="adm-brand" to="/admin/dashboard">
          <span className="adm-brand-mark" aria-hidden="true">m</span>
          <span>mạch<span className="adm-brand-dot">.</span></span>
        </Link>
        <nav className="adm-navigation" aria-label="Điều hướng quản trị">
          <NavLink to="/admin/dashboard"><BarChart3 size={19} aria-hidden="true" /> Tổng quan</NavLink>
          <NavLink to="/admin/orders"><ClipboardList size={19} aria-hidden="true" /> Đơn hàng</NavLink>
          <NavLink to="/admin/products"><Boxes size={19} aria-hidden="true" /> Sản phẩm</NavLink>
        </nav>
      </aside>
      <div className="adm-main">
        <div className="adm-topbar">
          <span>Quản trị cửa hàng</span>
          <div className="adm-topbar-actions">
            <ThemeToggleButton compact />
            <Link to="/">Về cửa hàng <ArrowUpRight size={15} aria-hidden="true" /></Link>
          </div>
        </div>
        <main className="adm-content">
          <div className="adm-demo-note">Dữ liệu mẫu · Chỉ lưu trên trình duyệt này</div>
          <Outlet context={{ orders, changeStatus }} />
        </main>
      </div>
    </div>
  )
}
