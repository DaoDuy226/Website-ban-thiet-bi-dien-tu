import { ArrowUpRight, BarChart3, Tag, TrendingUp } from 'lucide-react'
import { useEffect } from 'react'
import { Link, Navigate, NavLink, Outlet, useLocation } from 'react-router-dom'
import { clearAccessToken, getAccessToken } from '../api/client'
import { useAdminQuery } from '../services/adminOrders'
import { marketingCouponPreviewEnabled } from '../services/marketingCouponPreview'
import AdminQueryNotice from './AdminQueryNotice'
import './AdminOrders.css'
import './MarketingCoupons.css'

export default function MarketingCouponLayout() {
  const token = getAccessToken()
  const location = useLocation()
  const returnTo = location.pathname + location.search
  return token
    ? <VerifiedMarketingCouponLayout key={token} token={token} returnTo={returnTo} />
    : <Navigate to="/login" replace state={{ adminReturnTo: returnTo }} />
}

function VerifiedMarketingCouponLayout({ token, returnTo }) {
  const { data, error, reload } = useAdminQuery('/auth/me')
  const roles = Array.isArray(data?.roles) ? data.roles : []
  const isAdmin = roles.includes('Admin')
  const canManage = isAdmin || roles.includes('Marketing')
  const unauthorized = error?.response?.status === 401

  useEffect(() => {
    if (unauthorized && getAccessToken() === token) clearAccessToken()
  }, [token, unauthorized])

  if (unauthorized) return <Navigate to="/login" replace state={{ adminReturnTo: returnTo }} />
  if ((data && !canManage) || error?.response?.status === 403) {
    return <main className="container py-4"><h1>Không có quyền quản trị</h1><Link to="/">Về cửa hàng</Link></main>
  }
  if (!canManage) {
    return (
      <main className="container py-4">
        <AdminQueryNotice error={error} onRetry={reload} loadingLabel="Đang kiểm tra quyền quản trị…" />
      </main>
    )
  }

  return (
    <div className="adm-workspace">
      <aside className="adm-sidebar">
        <Link className="adm-brand" to={isAdmin ? '/admin/dashboard' : '/admin/promotions'}>
          <span className="adm-brand-mark" aria-hidden="true">m</span>
          <span>mạch<span className="adm-brand-dot">.</span></span>
        </Link>
        <nav className="adm-navigation" aria-label="Điều hướng khuyến mãi">
          {isAdmin && <NavLink to="/admin/dashboard"><BarChart3 size={19} aria-hidden="true" /> Tổng quan</NavLink>}
          <NavLink to="/admin/coupons"><Tag size={19} aria-hidden="true" /> Mã giảm giá</NavLink>
          <NavLink to="/admin/promotions"><TrendingUp size={19} aria-hidden="true" /> Khuyến mãi</NavLink>
        </nav>
      </aside>
      <div className="adm-main">
        <div className="adm-topbar">
          <span>Quản trị khuyến mãi</span>
          <Link to="/">Về cửa hàng <ArrowUpRight size={15} aria-hidden="true" /></Link>
        </div>
        <main className="adm-content">
          {marketingCouponPreviewEnabled && (
            <p className="adm-message mkt-preview">Chế độ xem trước · Dữ liệu thử nghiệm sẽ được đặt lại khi tải lại trang.</p>
          )}
          <Outlet />
        </main>
      </div>
    </div>
  )
}
