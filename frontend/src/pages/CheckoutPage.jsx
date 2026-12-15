import { ArrowLeft, Banknote, WalletCards } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useNavigate, useOutletContext } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderTotals } from '../components/OrderUI'
import { checkoutCoupon, formatMoney, getLatestPayment, getOrderTotals, saveOrder, toOrderItems, validateCoupon } from '../data/orders'

const trail = [{ to: '/cart', label: 'Giỏ hàng' }]
const addressFields = [
  { name: 'recipientName', label: 'Họ và tên', example: 'Họ tên người nhận', autoComplete: 'shipping name', maxLength: 100 },
  { name: 'phone', label: 'Số điện thoại', example: '0900 000 000', autoComplete: 'shipping tel', maxLength: 20 },
  { name: 'addressLine', label: 'Địa chỉ giao hàng', example: 'Số nhà, tên đường, phường/xã, tỉnh/thành phố', autoComplete: 'shipping street-address', maxLength: 250 },
]

function CheckoutPage() {
  const { cartItems, clearCart } = useOutletContext()
  const navigate = useNavigate()
  const submitting = useRef(false)
  const couponField = useRef(null)
  const [errors, setErrors] = useState({})
  const [saveError, setSaveError] = useState('')
  const [paymentMethod, setPaymentMethod] = useState('cod')
  const [couponInput, setCouponInput] = useState('')
  const [couponCode, setCouponCode] = useState('')
  const [couponError, setCouponError] = useState('')
  const items = toOrderItems(cartItems)
  const totals = getOrderTotals(items, couponCode)

  function applyCoupon() {
    const coupon = validateCoupon(couponInput, totals.subtotal)
    setCouponCode(coupon.code ?? '')
    setCouponError(coupon.error ?? '')
  }

  function removeCoupon() {
    setCouponInput('')
    setCouponCode('')
    setCouponError('')
    couponField.current.focus()
  }

  function clearFieldError(event) {
    const { name } = event.target
    if (errors[name]) setErrors({ ...errors, [name]: undefined })
  }

  function placeOrder(event) {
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
    let order
    try {
      order = saveOrder(items, { ...address, phone }, values.get('note').trim(), { paymentMethod, couponCode })
    } catch {
      submitting.current = false
      setSaveError('Trình duyệt chưa lưu được đơn. Giỏ hàng của bạn vẫn còn. Hãy bật bộ nhớ trang web và thử lại.')
      return
    }
    clearCart()
    const payment = getLatestPayment(order)
    const nextPage = payment ? `payments/${payment.paymentId}/demo` : 'confirmation'
    navigate(`/orders/${order.orderId}/${nextPage}`, { replace: true })
  }

  return (
    <OrderLayout title="Thanh toán" trail={trail} description="Nhập thông tin giao hàng và kiểm tra tổng tiền trước khi đặt hàng.">
      {items.length === 0 ? (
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
                <p className="order-muted">Đơn hàng trong chế độ thử nghiệm được lưu trên trình duyệt này.</p>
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
                <div role="radiogroup" aria-labelledby="payment-method-title">
                  <label className="order-payment">
                    <input type="radio" name="paymentMethod" value="cod" checked={paymentMethod === 'cod'} onChange={() => setPaymentMethod('cod')} />
                    <Banknote size={21} aria-hidden="true" />
                    <span><strong>Thanh toán khi nhận hàng (COD)</strong><span>Trả tiền cho người giao hàng khi nhận đơn.</span></span>
                  </label>
                  <label className="order-payment">
                    <input type="radio" name="paymentMethod" value="vnpay" checked={paymentMethod === 'vnpay'} onChange={() => setPaymentMethod('vnpay')} />
                    <WalletCards size={21} aria-hidden="true" />
                    <span><strong>VNPay</strong><span>Thanh toán trực tuyến · Chế độ thử nghiệm</span></span>
                  </label>
                </div>
              </section>
            </div>
            <aside className="order-card order-summary" aria-labelledby="checkout-summary">
              <h2 id="checkout-summary">Tóm tắt đơn hàng</h2>
              <OrderLines items={items} />
              <div className="order-coupon">
                <label htmlFor="checkout-coupon">Mã giảm giá</label>
                <div className="order-coupon-entry">
                  <input
                    id="checkout-coupon"
                    ref={couponField}
                    value={totals.couponCode ?? couponInput}
                    readOnly={Boolean(totals.couponCode)}
                    maxLength={32}
                    aria-describedby={totals.couponCode ? 'coupon-applied' : couponError ? 'coupon-error coupon-hint' : 'coupon-hint'}
                    aria-invalid={Boolean(couponError)}
                    autoComplete="off"
                    onChange={(event) => { setCouponInput(event.target.value); setCouponError('') }}
                    onKeyDown={(event) => {
                      if (event.key !== 'Enter') return
                      event.preventDefault()
                      if (!totals.couponCode) applyCoupon()
                    }}
                    placeholder="Nhập mã"
                  />
                  <button className="order-secondary" type="button" onClick={totals.couponCode ? removeCoupon : applyCoupon}>
                    {totals.couponCode ? 'Bỏ mã' : 'Áp dụng'}
                  </button>
                </div>
                {totals.couponCode ? (
                  <p id="coupon-applied" role="status" className="order-coupon-applied">Đã áp dụng mã {totals.couponCode}.</p>
                ) : (
                  <p id="coupon-hint" className="order-coupon-hint">
                    Giảm {formatMoney(checkoutCoupon.amount)} với mã <strong>{checkoutCoupon.code}</strong> cho đơn từ {formatMoney(checkoutCoupon.minimum)}.
                  </p>
                )}
                {couponError && <p id="coupon-error" role="alert" className="order-field-error">{couponError}</p>}
              </div>
              <OrderTotals amounts={totals} announceTotal />
              {saveError && <p className="order-field-error" role="alert">{saveError}</p>}
              <button className="button-primary order-submit" type="submit">
                {paymentMethod === 'cod' ? 'Đặt hàng COD' : 'Thanh toán qua VNPay'}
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
