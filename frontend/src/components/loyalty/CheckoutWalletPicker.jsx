export default function CheckoutWalletPicker({ coupons, selectedId, disabled, onSelect, onApply }) {
  const available = coupons.filter((coupon) => coupon.status === 'Unused')
  if (available.length === 0) return null

  return (
    <div className="loyalty-wallet-picker">
      <label htmlFor="checkout-wallet">Voucher trong ví</label>
      <div className="order-coupon-entry">
        <select id="checkout-wallet" value={selectedId ?? ''}
          onChange={(event) => onSelect(Number(event.target.value) || null)} disabled={disabled}>
          <option value="">Chọn voucher</option>
          {available.map((coupon) => <option key={coupon.id} value={coupon.id}>{coupon.couponCode}</option>)}
        </select>
        <button type="button" className="order-secondary" disabled={disabled || !available.some((coupon) => coupon.id === selectedId)}
          onClick={() => onApply(available.find((coupon) => coupon.id === selectedId))}>Dùng voucher</button>
      </div>
    </div>
  )
}
