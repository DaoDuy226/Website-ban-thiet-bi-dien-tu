import { lazy, Suspense } from 'react'
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import AdminOrdersLayout from './components/AdminOrdersLayout'
import RequireRole from './components/RequireRole'
import RouteErrorBoundary from './components/RouteErrorBoundary'
import AdminUsersPage from './pages/AdminUsersPage'
import AdminBannersPage from './pages/AdminBannersPage'
import { AdminOrderDetailPage, AdminOrderListPage } from './pages/AdminOrdersPage'
import { AdminReconciliationDetailPage, AdminReconciliationListPage } from './pages/AdminReconciliationPage'
import SiteLayout from './components/SiteLayout'
import AccountPage from './pages/AccountPage'
import AdminProductsPage from './pages/AdminProductsPage'
import AuthPage from './pages/AuthPage'
import CartPage from './pages/CartPage'
import CatalogPage from './pages/CatalogPage'
import CheckoutPage from './pages/CheckoutPage'
import ComparePage from './pages/ComparePage'
import { OrderConfirmationPage, OrderDetailPage, OrderHistoryPage } from './pages/OrdersPage'
import { VnpayOrderPaymentPage, VnpayReturnPage } from './pages/VnpayPages'
import WishlistPage from './pages/WishlistPage'

const HomePage = lazy(() => import('./pages/HomePage'))
const ProductDetailPage = lazy(() => import('./pages/ProductDetailPage'))
const AdminDashboardPage = lazy(() => import('./pages/AdminDashboardPage'))
const AdminFlashSalesPage = lazy(() => import('./pages/AdminFlashSalesPage'))
const MarketingCouponsPage = lazy(() => import('./pages/MarketingCouponsPage'))
const MarketingPromotionsPage = lazy(() => import('./pages/MarketingPromotionsPage'))

function App() {
  return (
    <RouteErrorBoundary>
      <BrowserRouter>
      <Routes>
        <Route element={<RequireRole allowedRoles={['Admin', 'Marketing']} />}>
          <Route element={<AdminOrdersLayout />}>
            <Route element={<RequireRole allowedRoles={['Admin']} />}>
            <Route path="admin/dashboard" element={<Suspense fallback={<p role="status">Đang tải Dashboard…</p>}><AdminDashboardPage /></Suspense>} />
            <Route path="admin/orders" element={<AdminOrderListPage />} />
            <Route path="admin/orders/:orderId" element={<AdminOrderDetailPage />} />
            <Route path="admin/reconciliations" element={<AdminReconciliationListPage />} />
            <Route path="admin/reconciliations/:kind/:caseId" element={<AdminReconciliationDetailPage />} />
            <Route path="admin/products" element={<AdminProductsPage />} />
            <Route path="admin/users" element={<AdminUsersPage />} />
            </Route>
            <Route path="admin/banners" element={<AdminBannersPage />} />
            <Route path="admin/flash-sales" element={<Suspense fallback={<p role="status">Đang tải Flash Sale…</p>}><AdminFlashSalesPage /></Suspense>} />
            <Route element={<Suspense fallback={<p role="status">Đang tải trang khuyến mãi…</p>}><Outlet /></Suspense>}>
              <Route path="admin/coupons" element={<MarketingCouponsPage />} />
              <Route path="admin/promotions" element={<MarketingPromotionsPage />} />
            </Route>
          </Route>
        </Route>
        <Route element={<SiteLayout />}>
          <Route index element={<Suspense fallback={<p className="container py-4" role="status">Đang tải trang chủ…</p>}><HomePage /></Suspense>} />
          <Route path="products" element={<CatalogPage />} />
          <Route path="products/:slug" element={<Suspense fallback={<p className="container py-4" role="status">Đang tải chi tiết sản phẩm…</p>}><ProductDetailPage /></Suspense>} />
          <Route path="categories/:categorySlug" element={<CatalogPage />} />
          <Route path="compare" element={<ComparePage />} />
          <Route path="wishlist" element={<WishlistPage />} />
          <Route path="login" element={<AuthPage key="login" />} />
          <Route path="register" element={<AuthPage key="register" />} />
          <Route path="account" element={<AccountPage />} />
          <Route path="cart" element={<CartPage />} />
          <Route path="checkout" element={<CheckoutPage />} />
          <Route path="orders" element={<OrderHistoryPage />} />
          <Route path="orders/:orderId" element={<OrderDetailPage />} />
          <Route path="orders/:orderId/confirmation" element={<OrderConfirmationPage />} />
          <Route path="orders/:orderId/payment-result" element={<VnpayOrderPaymentPage />} />
          <Route path="payments/vnpay/return" element={<VnpayReturnPage />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
      </BrowserRouter>
    </RouteErrorBoundary>
  )
}

export default App
