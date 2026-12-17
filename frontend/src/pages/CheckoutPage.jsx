import { ArrowLeft, Banknote } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useNavigate, useOutletContext } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderTotals } from '../components/OrderUI'
import { toOrderItems } from '../data/orders'
import { apiClient, getAccessToken } from '../api/client'

const trail = [{ to: '/cart', label: 'Giỏ hàng' }]
const addressFields = [
  { name: 'recipientName', label: 'Họ và tên', example: 'Họ tên người nhận', autoComplete: 'shipping name', maxLength: 100 },
  { name: 'phone', label: 'Số điện thoại', example: '0900 000 000', autoComplete: 'shipping tel', maxLength: 20 },
  { name: 'addressLine', label: 'Địa chỉ giao hàng', example: 'Số nhà, tên đường, phường/xã, tỉnh/thành phố', autoComplete: 'shipping street-address', maxLength: 250 },
]

function CheckoutPage() {
  const { cartItems, cartLoading, cartError, clearCart, refreshCart } = useOutletContext()
  const navigate = useNavigate()
  const submitting = useRef(false)
  const submission = useRef(null)
  const [errors, setErrors] = useState({})
  const [saveError, setSaveError] = useState('')
  const [saving, setSaving] = useState(false)
  const items = toOrderItems(cartItems)
  const subtotal = items.reduce((total, item) => total + item.lineTotal, 0)
  const totals = { subtotal, shippingFee: 0, discountAmount: 0, totalAmount: subtotal }

  function clearFieldError(event) {
    const { name } = event.target
    if (errors[name]) setErrors({ ...errors, [name]: undefined })
  }

  async function placeOrder(event) {
    event.preventDefault()
    if (submitting.current || items.length === 0) return

    const form = event.currentTarget
    const values = new FormData(form)
    const address = Object.fromEntries(addressFields.map(({ name }) => [name, values.get(name).trim()]))
    const phone = address.phone.replace(/[\s.-]/g, '').replace(/^\+84/, '0')
    const errors = {}
    if (!address.recipientName) errors.recipientName = 'Nhập họ và tên người nhận.'
    if (!/^0[1-9]\d{8,9}$/.test(phone)) errors.phone = 'Nhập số điện thoại Việt Nam hợp lệ.'
    if (!address.addressLine) errors.addressLine = 'Nhập địa chỉ giao hàng.'
    setErrors(errors)
    setSaveError('')
    const firstError = Object.keys(errors)[0]
    if (firstError) {
      form.elements.namedItem(firstError).focus()
      return
    }

    submitting.current = true
    setSaving(true)
    const payload = {
      shippingAddress: { ...address, phone },
      note: values.get('note').trim(),
      items: cartItems.map(({ variantId, quantity }) => ({ variantId, quantity })),
    }
    const signature = JSON.stringify(payload)
    if (submission.current?.signature !== signature) {
      submission.current = { signature, key: crypto.randomUUID() }
    }
    try {
      const { data: order } = await apiClient.post('/orders', payload, {
        headers: { 'Idempotency-Key': submission.current.key },
      })
      clearCart()
      navigate(`/orders/${order.orderId}/confirmation`, { replace: true })
    } catch (error) {
      setSaveError(error.response?.data?.detail || 'Không thể xác nhận đơn. Vui lòng thử lại.')
      if (error.response?.status === 409) await refreshCart()
    } finally {
      submitting.current = false
      setSaving(false)
    }
  }

  return (
    <OrderLayout title="Thanh toán" trail={trail} description="Nhập thông tin giao hàng và kiểm tra tổng tiền trước khi đặt hàng.">
      {!getAccessToken() ? (
        <OrderNotice title="Đăng nhập để đặt hàng" message="Hãy đăng nhập vào tài khoản khách hàng." to="/login" action="Đăng nhập" />
      ) : cartLoading ? <p role="status">Đang tải giỏ hàng…</p> : cartError ? (
        <OrderNotice title="Không thể tải giỏ hàng" message={cartError} to="/cart" action="Về giỏ hàng" />
      ) : items.length === 0 ? (
        <OrderNotice title="Giỏ hàng đang trống" message="Chọn sản phẩm để tiếp tục đặt hàng." to="/" action="Tiếp tục mua sắm" />
      ) : (
        <>
          <ol className="cart-steps order-steps" aria-label="Tiến trình đặt hàng">
            <li><span aria-hidden="true">1</span><Link to="/cart">Giỏ hàng</Link></li>
            <li aria-current="step"><span aria-hidden="true">2</span> Thanh toán</li>
            <li><span aria-hidden="true">3</span> Xác nhận</li>
          </ol>
          <form className="order-grid" noValidate onSubmit={placeOrder}>
            <div className="order-stack">
              <section className="order-card">
                <h2>Thông tin giao hàng</h2>
                <div className="order-fields">
                  {addressFields.map(({ name, label, example, autoComplete, maxLength }) => (
                    <div className={name === 'addressLine' ? 'order-field-wide' : undefined} key={name}>
                      <label htmlFor={name}>{label}</label>
                      <input
                        aria-describedby={errors[name] ? `${name}-error` : undefined}
                        aria-invalid={Boolean(errors[name])}
                        autoComplete={autoComplete}
                        id={name}
                        maxLength={maxLength}
                        name={name}
                        onChange={clearFieldError}
                        placeholder={example}
                        required
                        type={name === 'phone' ? 'tel' : 'text'}
                      />
                      {errors[name] && <p className="order-field-error" id={`${name}-error`}>{errors[name]}</p>}
                    </div>
                  ))}
                  <div className="order-field-wide">
                    <label htmlFor="note">Ghi chú giao hàng <span>(không bắt buộc)</span></label>
                    <textarea id="note" name="note" rows={3} maxLength={500} placeholder="Ví dụ: Gọi trước khi giao" />
                  </div>
                </div>
              </section>
              <section className="order-card" aria-labelledby="payment-method-title">
                <h2 id="payment-method-title">Phương thức thanh toán</h2>
                <div className="order-payment">
                    <Banknote size={21} aria-hidden="true" />
                    <span><strong>Thanh toán khi nhận hàng (COD)</strong><span>Trả tiền cho người giao hàng khi nhận đơn.</span></span>
                </div>
              </section>
            </div>
            <aside className="order-card order-summary" aria-labelledby="checkout-summary">
              <h2 id="checkout-summary">Tóm tắt đơn hàng</h2>
              <OrderLines items={items} />
              <OrderTotals amounts={totals} announceTotal />
              {saveError && <p className="order-field-error" role="alert">{saveError}</p>}
              <button className="button-primary order-submit" disabled={saving} type="submit">
                {saving ? 'Đang đặt hàng…' : 'Đặt hàng COD'}
              </button>
              <Link className="order-back" to="/cart"><ArrowLeft size={16} aria-hidden="true" /> Quay lại giỏ hàng</Link>
            </aside>
          </form>
        </>
      )}
    </OrderLayout>
  )
}

export default CheckoutPage
