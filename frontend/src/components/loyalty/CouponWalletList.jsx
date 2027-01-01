import { Link } from 'react-router-dom'

const statuses = { Unused: 'Chưa dùng', Used: 'Đã dùng', Expired: 'Hết hạn', Unavailable: 'Không khả dụng' }
const expiry = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' })

export default function CouponWalletList({ coupons }) {
  return (
    <section className="card shadow-sm loyalty-wallet" aria-labelledby="loyalty-wallet-title">
      <div className="card-body p-4">
        <h2 id="loyalty-wallet-title" className="h4">Ví voucher</h2>
        {coupons.length === 0 ? <p className="mb-0">Bạn chưa có voucher từ vòng quay.</p> : (
          <ul className="loyalty-wallet-list">
            {coupons.map((coupon) => (
              <li key={coupon.id}>
                <div>
                  <strong className="loyalty-code">{coupon.couponCode}</strong>
                  <small>Hạn dùng {expiry.format(new Date(coupon.expiresAt))} (giờ Việt Nam)</small>
                </div>
                <span className="loyalty-voucher-status" data-status={coupon.status}>{statuses[coupon.status]}</span>
                {coupon.status === 'Unused' && (
                  <Link className="btn btn-outline-primary btn-sm" to="/checkout" state={{ walletClaimId: coupon.id }}>Dùng voucher</Link>
                )}
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  )
}
