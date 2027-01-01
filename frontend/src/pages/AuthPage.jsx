import { useState } from 'react'
import { ArrowLeft, ArrowRight, LockKeyhole, Mail, Phone, UserRound } from 'lucide-react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { apiClient, saveAccessToken } from '../api/client'

function AuthPage() {
  const location = useLocation()
  const isRegister = location.pathname === '/register'
  const navigate = useNavigate()
  const [form, setForm] = useState({ fullName: '', email: '', password: '', phoneNumber: '' })
  const [error, setError] = useState('')
  const [success, setSuccess] = useState('')
  const [submitting, setSubmitting] = useState(false)

  function updateField(event) {
    setForm({ ...form, [event.target.name]: event.target.value })
    setError('')
    setSuccess('')
  }

  async function handleSubmit(event) {
    event.preventDefault()
    setSubmitting(true)
    setError('')
    setSuccess('')

    try {
      if (isRegister) {
        await apiClient.post('/auth/register', {
          fullName: form.fullName,
          email: form.email,
          password: form.password,
          phoneNumber: form.phoneNumber.trim() || undefined,
        })
        setSuccess('Tạo tài khoản thành công. Bạn có thể đăng nhập ngay.')
        return
      }

      const { data } = await apiClient.post('/auth/login', {
        email: form.email,
        password: form.password,
      })
      const token = data.accessToken ?? data.token

      if (!token) {
        setError('Máy chủ chưa trả về access token. Vui lòng kiểm tra cấu hình API.')
        return
      }

      saveAccessToken(token)
      const { adminReturnTo, orderReturnTo, loyaltyReturnTo } = location.state ?? {}
      if (data.user?.roles?.includes('Marketing') && !data.user.roles.includes('Admin')) {
        const marketingPaths = ['/admin/banners', '/admin/flash-sales', '/admin/coupons', '/admin/promotions']
        const path = typeof adminReturnTo === 'string' ? adminReturnTo.split(/[?#]/, 1)[0] : ''
        navigate(marketingPaths.includes(path) ? adminReturnTo : '/admin/promotions', { replace: true })
        return
      }
      const paymentRoute = typeof orderReturnTo === 'string' && /^\/orders\/[1-9]\d*\/payment-result$/.test(orderReturnTo)
      const adminRoute = typeof adminReturnTo === 'string' && adminReturnTo.startsWith('/admin/')
      const accountPath = loyaltyReturnTo === '/account?wheel=1' && data.user?.roles?.includes('Customer')
        ? loyaltyReturnTo : '/account'
      navigate(paymentRoute ? orderReturnTo : adminRoute ? adminReturnTo : accountPath, { replace: true })
    } catch (requestError) {
      const problem = requestError.response?.data
      const message = Object.values(problem?.errors ?? {}).flat().join(' ')
        || problem?.detail || problem?.message
      setError(
        message ||
          (requestError.response
            ? 'Thông tin chưa chính xác hoặc tài khoản chưa thể xử lý.'
            : 'Không thể kết nối đến API. Hãy kiểm tra địa chỉ máy chủ và thử lại.'),
      )
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <section className="auth-page">
      <div className="auth-card">
        <div className="auth-art">
          <Link className="brand brand-light" to="/">
            <span className="brand-mark">S</span><span>Shop Điện Tử SE347.R13</span>
          </Link>
          <div className="auth-art-copy">
            <span className="eyebrow">SHOP / MEMBER</span>
            <h1>Mỗi kết nối<br />bắt đầu từ <span>bạn.</span></h1>
            <p>Khám phá công nghệ theo cách riêng. Đăng nhập để tiếp tục hành trình.</p>
          </div>
          <div className="auth-art-shape auth-shape-one" />
          <div className="auth-art-shape auth-shape-two" />
          <span className="auth-art-caption">STAY CURIOUS. STAY CONNECTED.</span>
        </div>
        <div className="auth-form-panel">
          <Link className="back-home" to="/"><ArrowLeft size={16} /> Về trang chủ</Link>
          <span className="eyebrow">{isRegister ? 'BẮT ĐẦU KẾT NỐI' : 'CHÀO MỪNG TRỞ LẠI'}</span>
          <h2>{isRegister ? 'Tạo tài khoản' : 'Đăng nhập'}</h2>
          <p className="auth-intro">{isRegister ? 'Tạo tài khoản để nhận ưu đãi dành riêng cho bạn.' : 'Nhập thông tin để tiếp tục khám phá cùng Shop Điện Tử SE347.R13.'}</p>
          <form className="auth-form" onSubmit={handleSubmit}>
            {isRegister && (
              <label className="form-field">
                <span>Họ và tên</span>
                <span className="input-wrap"><UserRound size={17} /><input autoComplete="name" name="fullName" onChange={updateField} placeholder="Nguyễn Văn An" required value={form.fullName} /></span>
              </label>
            )}
            <label className="form-field">
              <span>Email</span>
              <span className="input-wrap"><Mail size={17} /><input autoComplete="email" name="email" onChange={updateField} placeholder="ten@email.com" required type="email" value={form.email} /></span>
            </label>
            {isRegister && (
              <label className="form-field">
                <span>Số điện thoại (không bắt buộc)</span>
                <span className="input-wrap"><Phone size={17} /><input autoComplete="tel" maxLength={20} name="phoneNumber" onChange={updateField} placeholder="090 123 4567" type="tel" value={form.phoneNumber} /></span>
              </label>
            )}
            <label className="form-field">
              <span>Mật khẩu</span>
              <span className="input-wrap"><LockKeyhole size={17} /><input autoComplete={isRegister ? 'new-password' : 'current-password'} minLength={6} name="password" onChange={updateField} placeholder="Tối thiểu 6 ký tự" required type="password" value={form.password} /></span>
            </label>
            {!isRegister && <div className="auth-remember"><label><input type="checkbox" /> Ghi nhớ đăng nhập</label><a href="mailto:hello@mach.vn">Quên mật khẩu?</a></div>}
            {error && <p className="form-alert form-alert-error" role="alert">{error}</p>}
            {success && <p className="form-alert form-alert-success" role="status">{success}</p>}
            <button className="button-primary auth-submit" disabled={submitting} type="submit">
              {submitting ? 'Đang xử lý…' : isRegister ? 'Tạo tài khoản' : 'Đăng nhập'}
              {!submitting && <ArrowRight size={17} />}
            </button>
          </form>
          <p className="auth-switch">
            {isRegister ? 'Đã có tài khoản?' : 'Chưa có tài khoản?'}{' '}
            <Link to={isRegister ? '/login' : '/register'}>{isRegister ? 'Đăng nhập' : 'Đăng ký ngay'}</Link>
          </p>
          <p className="auth-legal">Tiếp tục đồng nghĩa bạn đồng ý với Điều khoản sử dụng và Chính sách bảo mật của Shop Điện Tử SE347.R13.</p>
        </div>
      </div>
    </section>
  )
}

export default AuthPage
