const expiry = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' })

export default function CheckoutWalletPicker({ coupons, selectedId, disabled, onSelect, onApply }) {
  const available = coupons.filter((coupon) => coupon.status === 'Unused')
  if (available.length === 0) return null
  const selected = available.find((coupon) => coupon.id === selectedId)

  return (
    <div className="loyalty-wallet-picker">
      <label htmlFor="checkout-wallet">Voucher trong ví</label>
      <div className="order-coupon-entry">
        <select id="checkout-wallet" value={selected?.id ?? ''}
          onChange={(event) => onSelect(Number(event.target.value) || null)} disabled={disabled}>
          <option value="">Chọn voucher</option>
          {available.map((coupon) => <option key={coupon.id} value={coupon.id}>{coupon.couponCode} · Hạn {expiry.format(new Date(coupon.expiresAt))}</option>)}
        </select>
        <button type="button" className="order-secondary" disabled={disabled || !selected}
          onClick={() => onApply(selected)}>Dùng voucher</button>
      </div>
    </div>
  )
}
