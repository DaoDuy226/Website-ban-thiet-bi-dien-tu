import { ArrowLeft, Banknote, CreditCard } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useOutletContext } from 'react-router-dom'
import { OrderLayout, OrderLines, OrderNotice, OrderTotals } from '../components/OrderUI'
import { checkoutAccessError, checkoutPreconditions, needsCheckoutRefresh } from '../data/checkout'
import { vnpayLabel } from '../data/vnpayPayment'
import { toOrderItems } from '../data/orders'
import { apiClient, clearAccessToken, getAccessToken, useAccessToken } from '../api/client'
import { rememberVnpayOrder, vnpayEnabled, vnpayGatewayUrl, vnpayResultPath } from '../services/vnpay'
import { useLoyaltyProfile } from '../services/loyaltyService'
import CheckoutWalletPicker from '../components/loyalty/CheckoutWalletPicker'

const trail = [{ to: '/cart', label: 'Giỏ hàng' }]
const addressFields = [
  { name: 'recipientName', label: 'Họ và tên', example: 'Họ tên người nhận', autoComplete: 'shipping name', maxLength: 100 },
  { name: 'phone', label: 'Số điện thoại', example: '0900 000 000', autoComplete: 'shipping tel', maxLength: 20 },
  { name: 'addressLine', label: 'Địa chỉ giao hàng', example: 'Số nhà, tên đường, phường/xã, tỉnh/thành phố', autoComplete: 'shipping street-address', maxLength: 250 },
]

function CheckoutForm({ token }) {
  const { cartItems, cartVersion, cartLoading, cartBusy, cartError, clearCart, refreshCart } = useOutletContext()
  const navigate = useNavigate()
  const location = useLocation()
  const loyalty = useLoyaltyProfile(token)
  const [walletSelection, setWalletSelection] = useState(null)
  const submitting = useRef(false)
  const submission = useRef(null)
  const previewing = useRef(false)
  const couponField = useRef(null)
  const [errors, setErrors] = useState({})
  const [saveError, setSaveError] = useState('')
  const [saving, setSaving] = useState(false)
  const [paymentMethod, setPaymentMethod] = useState('cod')
  const [couponInput, setCouponInput] = useState('')
  const [couponError, setCouponError] = useState('')
  const [checkingCoupon, setCheckingCoupon] = useState(false)
  const [quote, setQuote] = useState(null)
  const items = toOrderItems(cartItems)
  const subtotal = items.reduce((total, item) => total + item.lineTotal, 0)
  const currentQuote = quote?.cartVersion === cartVersion ? quote : null
  const walletId = currentQuote?.walletClaimId ?? (walletSelection?.locationKey === location.key
    ? walletSelection.id : location.state?.walletClaimId)
  const appliedCode = currentQuote?.couponCode
  const payingWithVnpay = paymentMethod === 'vnpay'
  const unappliedCode = !appliedCode && Boolean(couponInput.trim())
  const unappliedWallet = !appliedCode && Boolean(walletId)
  const walletAvailable = loyalty.data?.claimedCoupons.some((coupon) => coupon.id === walletId && coupon.status === 'Unused')
  const totals = currentQuote ?? { subtotal, shippingFee: 0, discountAmount: 0, totalAmount: subtotal }

  function selectWallet(id) {
    setWalletSelection({ locationKey: location.key, id })
  }

  function clearWalletSelection() {
    selectWallet(null)
    setCouponError('')
  }

  async function updateCoupon(remove = false, walletCoupon = null) {
    if (previewing.current || submitting.current || cartBusy || (payingWithVnpay && !remove)) return
    const couponCode = remove ? null : walletCoupon?.couponCode ?? couponInput.trim()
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
      const { data } = await apiClient.post('/checkout/preview', {
        cartVersion, couponCode, ...(walletCoupon ? { walletClaimId: walletCoupon.id } : {}),
      })
      if (token !== getAccessToken()) return
      if (data.subtotal !== subtotal && !await refreshCart()) {
        if (token !== getAccessToken()) return
        setQuote(null)
        setCouponError('Chưa đồng bộ được giỏ hàng. Hãy tải lại trước khi áp dụng mã.')
        return
      }
      if (token !== getAccessToken()) return
      setQuote(data)
      setCouponInput(data.walletClaimId ? '' : data.couponCode ?? '')
      if (remove) selectWallet(null)
    } catch (error) {
      if (token !== getAccessToken()) return
      const accessError = checkoutAccessError(error.response?.status)
      if (accessError) {
        setQuote(null)
        setCouponError(accessError)
        if (error.response.status === 401) clearAccessToken()
        return
      }
      const problem = error.response?.data
      if (needsCheckoutRefresh(problem?.code)) {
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
    const preconditions = checkoutPreconditions(cartVersion, totals.totalAmount, appliedCode)
    if (!preconditions) {
      setSaveError('Hãy tải lại giỏ hàng trước khi đặt hàng.')
      return
    }
    if (payingWithVnpay && appliedCode) {
      setCouponError('Bỏ mã giảm giá hoặc chọn COD để tiếp tục.')
      return
    }
    if (unappliedWallet) {
      setCouponError('Áp dụng voucher đã chọn hoặc bỏ chọn trước khi đặt hàng.')
      return
    }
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
      paymentMethod,
      shippingAddress: { ...address, phone },
      note: values.get('note').trim(),
      items: cartItems.map(({ variantId, quantity }) => ({ variantId, quantity })),
      ...preconditions,
      ...(currentQuote?.walletClaimId ? { walletClaimId: currentQuote.walletClaimId } : {}),
    }
    const signature = JSON.stringify(payload)
    if (submission.current?.signature !== signature) {
      submission.current = { signature, key: crypto.randomUUID() }
    }
    try {
      const { data: order } = await apiClient.post('/orders', payload, {
        headers: { 'Idempotency-Key': submission.current.key },
      })
      if (token !== getAccessToken()) return
      clearCart()
      if (order.paymentMethod === 'vnpay') {
        rememberVnpayOrder(order, submission.current.key)
        const gateway = vnpayGatewayUrl(order.paymentUrl)
        const amountChanged = order.totalAmount !== totals.totalAmount
        if (gateway && !amountChanged) window.location.assign(gateway)
        else navigate(vnpayResultPath(order.orderId), { replace: true, state: { amountChanged } })
        return
      }
      navigate('/orders/' + order.orderId + '/confirmation', { replace: true, state: { paymentMismatch: payingWithVnpay, amountChanged: order.totalAmount !== totals.totalAmount } })
    } catch (error) {
      if (token !== getAccessToken()) return
      const accessError = checkoutAccessError(error.response?.status)
      if (accessError) {
        setQuote(null)
        setSaveError(accessError)
        if (error.response.status === 401) clearAccessToken()
        return
      }
      const problem = error.response?.data
      if (problem?.code === 'COUPON_UNAVAILABLE' || needsCheckoutRefresh(problem?.code)) {
        setQuote(null)
      }
      if (problem?.code === 'COUPON_UNAVAILABLE' && currentQuote?.walletClaimId) loyalty.retry()
      setSaveError(problem?.detail || 'Không thể xác nhận đơn. Vui lòng thử lại.')
      if (error.response?.status === 409 && problem?.code !== 'COUPON_UNAVAILABLE') await refreshCart()
    } finally {
      submitting.current = false
      setSaving(false)
    }
  }

  return (
    <OrderLayout title="Thanh toán" trail={trail} description="Nhập thông tin giao hàng và kiểm tra tổng tiền trước khi đặt hàng.">
      {!token ? (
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
                {vnpayEnabled ? (
                  <div className="order-payment-options" role="radiogroup" aria-labelledby="payment-method-title">
                    <label className="order-payment">
                      <input type="radio" name="paymentMethod" value="cod" checked={!payingWithVnpay} disabled={saving || checkingCoupon || cartBusy} onChange={() => setPaymentMethod('cod')} />
                      <Banknote size={21} aria-hidden="true" />
                      <span><strong>Thanh toán khi nhận hàng (COD)</strong><span>Trả tiền cho người giao hàng khi nhận đơn.</span></span>
                    </label>
                    <label className="order-payment">
                      <input type="radio" name="paymentMethod" value="vnpay" checked={payingWithVnpay} disabled={saving || checkingCoupon || cartBusy} onChange={() => setPaymentMethod('vnpay')} />
                      <CreditCard size={21} aria-hidden="true" />
                      <span><strong>{vnpayLabel}</strong><span>Tiếp tục trên cổng thanh toán VNPay.</span></span>
                    </label>
                  </div>
                ) : (
                  <div className="order-payment">
                    <Banknote size={21} aria-hidden="true" />
                    <span><strong>Thanh toán khi nhận hàng (COD)</strong><span>Trả tiền cho người giao hàng khi nhận đơn.</span></span>
                  </div>
                )}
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
                    readOnly={Boolean(appliedCode) || payingWithVnpay}
                    disabled={saving || checkingCoupon || cartBusy}
                    maxLength={50}
                    autoComplete="off"
                    autoCapitalize="characters"
                    spellCheck={false}
                    aria-invalid={Boolean(couponError)}
                    aria-describedby={couponError ? "coupon-error" : payingWithVnpay ? "vnpay-coupon-note" : appliedCode ? "coupon-applied" : undefined}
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
                    disabled={saving || checkingCoupon || cartBusy || (payingWithVnpay && !appliedCode)}
                    onClick={() => updateCoupon(Boolean(appliedCode))}
                  >
                    {checkingCoupon ? 'Đang kiểm tra…' : appliedCode ? 'Bỏ mã' : 'Áp dụng'}
                  </button>
                </div>
                {payingWithVnpay && <p id="vnpay-coupon-note" className="order-coupon-hint">Mã giảm giá hiện dùng cho COD. Nếu đã áp mã, hãy bỏ mã trước khi thanh toán VNPay.</p>}
                {loyalty.data && (
                  <CheckoutWalletPicker coupons={loyalty.data.claimedCoupons} selectedId={walletId}
                    disabled={saving || checkingCoupon || cartBusy || payingWithVnpay || Boolean(appliedCode)}
                    onSelect={selectWallet} onApply={(coupon) => void updateCoupon(false, coupon)} />
                )}
                {unappliedWallet && (
                  <>
                    <p className="order-coupon-hint" role="status">
                      {payingWithVnpay ? 'Chọn COD để dùng voucher trong ví.'
                        : loyalty.loading ? 'Đang kiểm tra voucher đã chọn…'
                          : walletAvailable ? 'Voucher chưa áp dụng. Bấm Dùng voucher hoặc bỏ chọn để tiếp tục.'
                            : 'Voucher đã chọn hiện không khả dụng.'}
                    </p>
                    <button className="order-secondary" type="button" disabled={saving || checkingCoupon || cartBusy}
                      onClick={clearWalletSelection}>Bỏ chọn voucher</button>
                  </>
                )}
                {appliedCode && <p id="coupon-applied" role="status" className="order-coupon-applied">Đã áp dụng mã {appliedCode}.</p>}
                {couponError && <p id="coupon-error" role="alert" className="order-field-error">{couponError}</p>}
                {unappliedCode && (payingWithVnpay || couponError || saveError) && (
                  <button className="order-secondary" type="button" disabled={saving || checkingCoupon || cartBusy} onClick={clearCouponInput}>
                    Bỏ mã chưa áp dụng
                  </button>
                )}
              </div>
              {(currentQuote?.freeShippingReason === 'LOYALTY_TIER' || (!currentQuote && loyalty.data?.freeShippingUnlocked)) && (
                <p className="order-coupon-applied">Miễn phí vận chuyển theo hạng {loyalty.data?.tier ?? 'thành viên'}.</p>
              )}
              <OrderTotals amounts={totals} announceTotal />
              {saveError && <p className="order-field-error" role="alert">{saveError}</p>}
              <button className="button-primary order-submit" disabled={saving || checkingCoupon || cartBusy || unappliedWallet || (payingWithVnpay && (Boolean(appliedCode) || unappliedCode))} type="submit">
                {saving ? 'Đang đặt hàng…' : payingWithVnpay ? 'Thanh toán qua VNPay' : 'Đặt hàng COD'}
              </button>
              <Link className="order-back" to="/cart"><ArrowLeft size={16} aria-hidden="true" /> Quay lại giỏ hàng</Link>
            </aside>
          </form>
        </>
      )}
    </OrderLayout>
  )
}

export default function CheckoutPage() {
  const token = useAccessToken()
  return <CheckoutForm key={token} token={token} />
}
