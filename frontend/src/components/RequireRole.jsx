import { useEffect, useState } from 'react'
import { Link, Navigate, Outlet, useLocation, useOutletContext } from 'react-router-dom'
import { apiClient, clearAccessToken, getAccessToken, useAccessToken } from '../api/client'

export default function RequireRole({ allowedRoles }) {
  const inherited = useOutletContext()
  const location = useLocation()
  const token = useAccessToken()
  const [access, setAccess] = useState(null)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    if (!token || inherited) return
    const controller = new AbortController()
    apiClient.get('/auth/me', { signal: controller.signal })
      .then(({ data }) => {
        if (controller.signal.aborted || getAccessToken() !== token) return
        setAccess({ token, attempt, roles: Array.isArray(data?.roles) ? data.roles : [] })
      })
      .catch((error) => {
        if (controller.signal.aborted || getAccessToken() !== token) return
        const status = error.response?.status
        if (status === 401) clearAccessToken()
        setAccess({ token, attempt, status: status === 403 ? 'denied' : 'error' })
      })
    return () => controller.abort()
  }, [token, attempt, inherited])

  if (!token) return <Navigate to="/login" replace state={{ adminReturnTo: location.pathname + location.search }} />
  if (!inherited && (access?.token !== token || access.attempt !== attempt)) {
    return <p className="container py-4" role="status">Đang kiểm tra quyền quản trị…</p>
  }
  const roles = inherited?.roles ?? access.roles
  if (roles?.some((role) => allowedRoles.includes(role))) return <Outlet context={{ roles }} />
  if (roles || access.status === 'denied') {
    return <main className="container py-4"><h1>Không có quyền quản trị</h1><Link to="/">Về cửa hàng</Link></main>
  }
  return (
    <main className="container py-4">
      <p role="alert">Không thể xác minh quyền quản trị.</p>
      <button className="button-primary" type="button" onClick={() => setAttempt((value) => value + 1)}>Thử lại</button>
    </main>
  )
}
