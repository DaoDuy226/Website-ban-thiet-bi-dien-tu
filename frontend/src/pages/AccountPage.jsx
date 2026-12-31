import { useEffect, useState } from 'react'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { apiClient, clearAccessToken, useAccessToken } from '../api/client'
import MemberTierCard from '../components/loyalty/MemberTierCard'
import CouponWalletList from '../components/loyalty/CouponWalletList'
import { useLoyaltyProfile } from '../services/loyaltyService'

function AccountLoyalty({ token }) {
  const loyalty = useLoyaltyProfile(token)
  return (
    <div className="loyalty-account">
      {loyalty.loading && <p role="status">Đang tải hạng thành viên và ví voucher…</p>}
      {loyalty.error && <div role="alert">{loyalty.error} <button className="btn btn-outline-secondary btn-sm" type="button" onClick={loyalty.retry}>Thử lại</button></div>}
      {loyalty.data && <>
        <MemberTierCard profile={loyalty.data} />
        <CouponWalletList coupons={loyalty.data.claimedCoupons} />
      </>}
    </div>
  )
}

function AccountDetails({ token }) {
  const navigate = useNavigate()
  const [profile, setProfile] = useState(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()

    apiClient.get('/auth/me', { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted) setProfile(data)
      })
      .catch((requestError) => {
        if (controller.signal.aborted) return
        if (requestError.response?.status === 401) {
          clearAccessToken()
          navigate('/login', { replace: true })
          return
        }
        setError('Không thể tải thông tin tài khoản. Vui lòng thử lại.')
      })

    return () => controller.abort()
  }, [attempt, navigate])

  function signOut() {
    clearAccessToken()
    navigate('/login', { replace: true })
  }

  function retry() {
    setError('')
    setAttempt((previous) => previous + 1)
  }

  return (
    <section className="container py-5">
      <div className="card shadow-sm mx-auto loyalty-account-details">
        <div className="card-body p-4">
          <h1 className="h3 mb-4">Tài khoản của tôi</h1>
          {error && (
            <>
              <p role="alert">{error}</p>
              <button className="btn btn-primary mb-3" onClick={retry} type="button">Thử lại</button>
            </>
          )}
          {!profile && !error && <p role="status">Đang tải thông tin tài khoản…</p>}
          {profile && (
            <dl className="text-break">
              <dt>Họ và tên</dt>
              <dd>{profile.fullName}</dd>
              <dt>Email</dt>
              <dd>{profile.email}</dd>
              <dt>Số điện thoại</dt>
              <dd>{profile.phoneNumber || 'Chưa cập nhật'}</dd>
            </dl>
          )}
          <div className="d-flex flex-wrap gap-2">
            {profile && <Link className="btn btn-primary" to="/orders">Đơn hàng của tôi</Link>}
            <button className="btn btn-outline-secondary" onClick={signOut} type="button">Đăng xuất</button>
          </div>
        </div>
      </div>
      {profile?.roles?.includes('Customer') && <AccountLoyalty token={token} />}
    </section>
  )
}

export default function AccountPage() {
  const token = useAccessToken()
  return token ? <AccountDetails key={token} token={token} /> : <Navigate replace to="/login" />
}
