import { ArrowUpRight, BarChart3, Boxes, ClipboardList, Image, Package, Receipt, Tag, TrendingUp, Users, Zap } from 'lucide-react'
import { useState } from 'react'
import { Link, NavLink, Outlet, useOutletContext } from 'react-router-dom'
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
  const access = useOutletContext()
  const isAdmin = access.roles.includes('Admin')
  return (
    <div className="adm-workspace">
      <aside className="adm-sidebar">
        <Link className="adm-brand" to={isAdmin ? '/admin/dashboard' : '/admin/promotions'}>
          <span className="brand-mark" aria-hidden="true">S</span>
          <span>Shop Điện Tử Se347.R13</span>
        </Link>
        <nav className="adm-navigation" aria-label="Điều hướng quản trị">
          {isAdmin && <>
          <NavLink to="/admin/dashboard"><BarChart3 size={19} aria-hidden="true" /> Tổng quan</NavLink>
          <NavLink to="/admin/orders"><ClipboardList size={19} aria-hidden="true" /> Đơn hàng</NavLink>
          <NavLink to="/admin/reconciliations"><Receipt size={19} aria-hidden="true" /> Đối soát thanh toán</NavLink>
          <NavLink to="/admin/products"><Boxes size={19} aria-hidden="true" /> Sản phẩm</NavLink>
          <NavLink to="/admin/users"><Users size={19} aria-hidden="true" /> Người dùng</NavLink>
          </>}
          <NavLink to="/admin/banners"><Image size={19} aria-hidden="true" /> Banner</NavLink>
          <NavLink to="/admin/flash-sales"><Zap size={19} aria-hidden="true" /> Flash sale</NavLink>
          <NavLink to="/admin/coupons"><Tag size={19} aria-hidden="true" /> Mã giảm giá</NavLink>
          <NavLink to="/admin/promotions"><TrendingUp size={19} aria-hidden="true" /> Khuyến mãi</NavLink>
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
          <Outlet context={access} />
        </main>
      </div>
    </div>
  )
}
