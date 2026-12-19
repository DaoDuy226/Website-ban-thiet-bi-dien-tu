import { ArrowLeft, Banknote } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useNavigate, useOutletContext } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderTotals } from '../components/OrderUI'
import { toOrderItems } from '../data/orders'
import { apiClient, getAccessToken } from '../api/client'

const trail = [{ to: '/cart', label: 'Giỏ hàng' }]
const cartConflicts = ['CART_CHANGED', 'CART_EMPTY', 'PRODUCT_UNAVAILABLE', 'INSUFFICIENT_STOCK']
const addressFields = [
  { name: 'recipientName', label: 'Họ và tên', example: 'Họ tên người nhận', autoComplete: 'shipping name', maxLength: 100 },
  { name: 'phone', label: 'Số điện thoại', example: '0900 000 000', autoComplete: 'shipping tel', maxLength: 20 },
  { name: 'addressLine', label: 'Địa chỉ giao hàng', example: 'Số nhà, tên đường, phường/xã, tỉnh/thành phố', autoComplete: 'shipping street-address', maxLength: 250 },
]

function CheckoutPage() {
  const { cartItems, cartVersion, cartLoading, cartBusy, cartError, clearCart, refreshCart } = useOutletContext()
  const navigate = useNavigate()
  const submitting = useRef(false)
  const submission = useRef(null)
  const previewing = useRef(false)
  const couponField = useRef(null)
  const [errors, setErrors] = useState({})
  const [saveError, setSaveError] = useState('')
  const [saving, setSaving] = useState(false)
  const [couponInput, setCouponInput] = useState('')
  const [couponError, setCouponError] = useState('')
  const [checkingCoupon, setCheckingCoupon] = useState(false)
  const [quote, setQuote] = useState(null)
  const items = toOrderItems(cartItems)
  const subtotal = items.reduce((total, item) => total + item.lineTotal, 0)
  const currentQuote = quote?.cartVersion === cartVersion ? quote : null
  const appliedCode = currentQuote?.couponCode
  const unappliedCode = !appliedCode && Boolean(couponInput.trim())
  const totals = currentQuote ?? { subtotal, shippingFee: 0, discountAmount: 0, totalAmount: subtotal }

  async function updateCoupon(remove = false) {
    if (previewing.current || submitting.current || cartBusy) return
    const couponCode = remove ? null : couponInput.trim()
    if (!remove && !couponCode) {
      setCouponError('Nhập mã giảm giá để áp dụng.')
      couponField.current?.focus()
      return
    }
    if (!cartVersion) {
      setCouponError('Chưa thể kiểm tra giỏ hàng. Vui lòng thử lại.')
      return
    }

    previewing.current = true
    setCheckingCoupon(true)
    setCouponError('')
    setSaveError('')
    try {
      const { data } = await apiClient.post('/checkout/preview', { cartVersion, couponCode })
      if (data.subtotal !== subtotal) await refreshCart()
      setQuote(data)
      setCouponInput(data.couponCode ?? '')
    } catch (error) {
      const problem = error.response?.data
      if (cartConflicts.includes(problem?.code)) {
        setQuote(null)
        await refreshCart()
      }
      setCouponError(error.response?.status === 404
        ? 'Hiện chưa thể kiểm tra mã giảm giá. Vui lòng thử lại sau.'
        : problem?.detail || 'Không thể kiểm tra mã giảm giá. Vui lòng thử lại.')
    } finally {
      previewing.current = false
      setCheckingCoupon(false)
    }
  }

  function clearCouponInput() {
    setCouponInput('')
    setCouponError('')
    setSaveError('')
    couponField.current?.focus()
  }

  function clearFieldError(event) {
    const { name } = event.target
    if (errors[name]) setErrors({ ...errors, [name]: undefined })
  }

  async function placeOrder(event) {
    event.preventDefault()
    if (submitting.current || previewing.current || cartBusy || items.length === 0) return
    if (unappliedCode) {
      setCouponError(couponError || 'Áp dụng mã giảm giá hoặc bỏ mã trước khi đặt hàng.')
      couponField.current?.focus()
      return
    }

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
      ...(currentQuote && {
        cartVersion: currentQuote.cartVersion,
        expectedTotalAmount: currentQuote.totalAmount,
        couponCode: currentQuote.couponCode,
      }),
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
      const problem = error.response?.data
      if (problem?.code === 'COUPON_UNAVAILABLE' || problem?.code === 'CHECKOUT_CHANGED' || cartConflicts.includes(problem?.code)) {
        setQuote(null)
      }
      setSaveError(problem?.detail || 'Không thể xác nhận đơn. Vui lòng thử lại.')
      if (error.response?.status === 409 && problem?.code !== 'COUPON_UNAVAILABLE') await refreshCart()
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
              <div className="order-coupon" aria-busy={checkingCoupon}>
                <label htmlFor="checkout-coupon">Mã giảm giá</label>
                <div className="order-coupon-entry">
                  <input
                    ref={couponField}
                    id="checkout-coupon"
                    value={appliedCode ?? couponInput}
                    readOnly={Boolean(appliedCode)}
                    disabled={saving || checkingCoupon || cartBusy}
                    maxLength={50}
                    autoComplete="off"
                    autoCapitalize="characters"
                    spellCheck={false}
                    aria-invalid={Boolean(couponError)}
                    aria-describedby={couponError ? "coupon-error" : appliedCode ? "coupon-applied" : undefined}
                    onChange={(event) => { setCouponInput(event.target.value); setCouponError('') }}
                    onKeyDown={(event) => {
                      if (event.key !== 'Enter' || event.nativeEvent.isComposing) return
                      event.preventDefault()
                      if (!appliedCode) void updateCoupon()
                    }}
                  />
                  <button
                    className="order-secondary"
                    type="button"
                    disabled={saving || checkingCoupon || cartBusy}
                    onClick={() => updateCoupon(Boolean(appliedCode))}
                  >
                    {checkingCoupon ? 'Đang kiểm tra…' : appliedCode ? 'Bỏ mã' : 'Áp dụng'}
                  </button>
                </div>
                {appliedCode && <p id="coupon-applied" role="status" className="order-coupon-applied">Đã áp dụng mã {appliedCode}.</p>}
                {couponError && <p id="coupon-error" role="alert" className="order-field-error">{couponError}</p>}
                {unappliedCode && (couponError || saveError) && (
                  <button className="order-secondary" type="button" disabled={saving || checkingCoupon || cartBusy} onClick={clearCouponInput}>
                    Bỏ mã chưa áp dụng
                  </button>
                )}
              </div>
              <OrderTotals amounts={totals} announceTotal />
              {saveError && <p className="order-field-error" role="alert">{saveError}</p>}
              <button className="button-primary order-submit" disabled={saving || checkingCoupon || cartBusy} type="submit">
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
