import { lazy, Suspense } from 'react'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import AdminOrdersLayout from './components/AdminOrdersLayout'
import RequireAdmin from './components/RequireAdmin'
import { AdminOrderDetailPage, AdminOrderListPage } from './pages/AdminOrdersPage'
import SiteLayout from './components/SiteLayout'
import AccountPage from './pages/AccountPage'
import AdminProductsPage from './pages/AdminProductsPage'
import AuthPage from './pages/AuthPage'
import CartPage from './pages/CartPage'
import CatalogPage from './pages/CatalogPage'
import CheckoutPage from './pages/CheckoutPage'
import ComparePage from './pages/ComparePage'
import { OrderConfirmationPage, OrderDetailPage, OrderHistoryPage } from './pages/OrdersPage'
import { MockVnpayPage, PaymentResultPage } from './pages/PaymentPages'
import ProductDetailPage from './pages/ProductDetailPage'
import WishlistPage from './pages/WishlistPage'

const HomePage = lazy(() => import('./pages/HomePage'))

const AdminDashboardPage = lazy(() => import('./pages/AdminDashboardPage'))
const AdminFlashSalesPage = lazy(() => import('./pages/AdminFlashSalesPage'))

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<RequireAdmin />}>
          <Route element={<AdminOrdersLayout />}>
            <Route path="admin/dashboard" element={<Suspense fallback={<p role="status">Đang tải Dashboard…</p>}><AdminDashboardPage /></Suspense>} />
            <Route path="admin/orders" element={<AdminOrderListPage />} />
            <Route path="admin/orders/:orderId" element={<AdminOrderDetailPage />} />
            <Route path="admin/products" element={<AdminProductsPage />} />
            <Route path="admin/flash-sales" element={<Suspense fallback={<p role="status">Đang tải Flash Sale…</p>}><AdminFlashSalesPage /></Suspense>} />
          </Route>
        </Route>
        <Route element={<SiteLayout />}>
          <Route index element={<Suspense fallback={<p className="container py-4" role="status">Đang tải trang chủ…</p>}><HomePage /></Suspense>} />
          <Route path="products" element={<CatalogPage />} />
          <Route path="products/:slug" element={<ProductDetailPage />} />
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
          <Route path="orders/:orderId/payments/:paymentId" element={<PaymentResultPage />} />
          <Route path="orders/:orderId/payments/:paymentId/demo" element={<MockVnpayPage />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  )
}

export default App
