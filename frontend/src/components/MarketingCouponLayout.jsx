import { Outlet } from 'react-router-dom'
import { marketingCouponPreviewEnabled } from '../services/marketingCouponPreview'
import './MarketingCoupons.css'

export default function MarketingCouponLayout() {
  return (
    <>
      {marketingCouponPreviewEnabled && (
        <p className="adm-message mkt-preview">Chế độ xem trước · Dữ liệu thử nghiệm sẽ được đặt lại khi tải lại trang.</p>
      )}
      <Outlet />
    </>
  )
}
