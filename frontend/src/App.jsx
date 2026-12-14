import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import SiteLayout from './components/SiteLayout'
import AccountPage from './pages/AccountPage'
import AdminProductsPage from './pages/AdminProductsPage'
import AuthPage from './pages/AuthPage'
import CartPage from './pages/CartPage'
import CheckoutPage from './pages/CheckoutPage'
import HomePage from './pages/HomePage'
import { OrderConfirmationPage, OrderDetailPage, OrderHistoryPage } from './pages/OrdersPage'
import { MockVnpayPage, PaymentResultPage } from './pages/PaymentPages'

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<SiteLayout />}>
          <Route index element={<HomePage />} />
          <Route path="login" element={<AuthPage key="login" />} />
          <Route path="register" element={<AuthPage key="register" />} />
          <Route path="account" element={<AccountPage />} />
          <Route path="admin/products" element={<AdminProductsPage />} />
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
