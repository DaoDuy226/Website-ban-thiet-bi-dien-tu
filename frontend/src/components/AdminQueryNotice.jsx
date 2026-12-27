import { Link, useLocation } from 'react-router-dom'
import { adminRequestError } from '../services/adminOrders'

export default function AdminQueryNotice({ error, onRetry, loadingLabel }) {
  const location = useLocation()
  if (!error) return <p className="adm-card" role="status">{loadingLabel}</p>

  const status = error.response?.status
  return (
    <div className="adm-card">
      <p className="adm-message adm-message-error" role="alert">{adminRequestError(error)}</p>
      {status === 401 ? (
        <Link className="adm-button adm-button-outline" to="/login" state={{ adminReturnTo: location.pathname + location.search }}>Đăng nhập lại</Link>
      ) : (
        <button type="button" className="adm-button adm-button-outline" onClick={onRetry}>Thử tải lại</button>
      )}
    </div>
  )
}
