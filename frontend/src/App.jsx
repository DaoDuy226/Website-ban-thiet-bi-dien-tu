import { lazy, Suspense } from 'react'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import AdminOrdersLayout from './components/AdminOrdersLayout'
import { AdminOrderDetailPage, AdminOrderListPage } from './pages/AdminOrdersPage'
import SiteLayout from './components/SiteLayout'
import AdminProductsPage from './pages/AdminProductsPage'
import AuthPage from './pages/AuthPage'
import HomePage from './pages/HomePage'

const AdminDashboardPage = lazy(() => import('./pages/AdminDashboardPage'))

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AdminOrdersLayout />}>
          <Route path="admin/dashboard" element={<Suspense fallback={<p role="status">Đang tải Dashboard…</p>}><AdminDashboardPage /></Suspense>} />
          <Route path="admin/orders" element={<AdminOrderListPage />} />
          <Route path="admin/orders/:orderId" element={<AdminOrderDetailPage />} />
        </Route>
        <Route element={<SiteLayout />}>
          <Route index element={<HomePage />} />
          <Route path="login" element={<AuthPage key="login" />} />
          <Route path="register" element={<AuthPage key="register" />} />
          <Route path="admin/products" element={<AdminProductsPage />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  )
}

export default App
