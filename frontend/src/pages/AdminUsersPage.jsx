import { useRef, useState } from 'react'
import { apiClient } from '../api/client'
import { AdminPageHeading } from '../components/AdminOrdersLayout'
import AdminQueryNotice from '../components/AdminQueryNotice'
import { adminRequestError, useAdminQuery } from '../services/adminOrders'

const pageSize = 20
const roles = ['Admin', 'Customer', 'Marketing']

function nextMarketingRoles(currentRoles) {
  const customerRoles = currentRoles.includes('Customer') ? ['Customer'] : []
  if (!currentRoles.includes('Marketing')) return [...customerRoles, 'Marketing']
  return customerRoles.length || currentRoles.includes('Admin') ? customerRoles : ['Customer']
}

export default function AdminUsersPage() {
  const [keyword, setKeyword] = useState('')
  const [filters, setFilters] = useState({ q: '', role: '', page: 1 })
  const [saving, setSaving] = useState(null)
  const [notice, setNotice] = useState(null)
  const savingRef = useRef(false)
  const params = new URLSearchParams({ page: String(filters.page), pageSize: String(pageSize) })
  if (filters.q) params.set('q', filters.q)
  if (filters.role) params.set('role', filters.role)
  const { data, error, reload } = useAdminQuery('/admin/users', params.toString())
  const totalPages = Math.max(1, Math.ceil((data?.totalCount ?? 0) / pageSize))

  async function toggleMarketing(user) {
    if (savingRef.current) return
    const wasMarketing = user.roles.includes('Marketing')
    const action = wasMarketing ? 'Gỡ' : 'Gán'
    if (!window.confirm(`${action} quyền Marketing cho ${user.email || user.fullName}?`)) return

    savingRef.current = true
    setSaving(user.id)
    setNotice(null)
    try {
      await apiClient.put(`/admin/users/${encodeURIComponent(user.id)}/roles`, {
        roles: nextMarketingRoles(user.roles),
      })
      setNotice({ message: `Đã ${action.toLowerCase()} quyền Marketing cho ${user.email || user.fullName}.` })
      if (wasMarketing && filters.role === 'Marketing' && data.items.length === 1 && filters.page > 1) {
        setFilters({ ...filters, page: filters.page - 1 })
      } else {
        reload()
      }
    } catch (failure) {
      const fields = Object.values(failure.response?.data?.errors ?? {}).flat().join(' ')
      setNotice({ error: true, message: fields || adminRequestError(failure) })
      reload()
    } finally {
      savingRef.current = false
      setSaving(null)
    }
  }

  return (
    <section>
      <AdminPageHeading title="Quản lý người dùng" description="Tìm tài khoản, gán hoặc gỡ quyền Marketing. Thay đổi có hiệu lực với phiên đăng nhập mới của người dùng." />
      <form className="adm-card d-flex flex-wrap align-items-end gap-2 mb-3" onSubmit={(event) => {
        event.preventDefault()
        setFilters({ ...filters, q: keyword.trim(), page: 1 })
      }}>
        <label className="flex-grow-1">Email hoặc họ tên
          <input className="form-control" disabled={Boolean(saving)} maxLength={256} value={keyword} onChange={(event) => setKeyword(event.target.value)} />
        </label>
        <label>Vai trò
          <select className="form-select" disabled={Boolean(saving)} value={filters.role} onChange={(event) => setFilters({ ...filters, role: event.target.value, page: 1 })}>
            <option value="">Tất cả</option>
            {roles.map((role) => <option key={role}>{role}</option>)}
          </select>
        </label>
        <button className="adm-button" disabled={Boolean(saving)} type="submit">Tìm người dùng</button>
      </form>
      {notice && <p className={notice.error ? 'adm-message adm-message-error' : 'adm-message'} role={notice.error ? 'alert' : 'status'}>{notice.message}</p>}
      {!data ? <AdminQueryNotice error={error} loadingLabel="Đang tải người dùng…" onRetry={reload} /> : (
        <div className="adm-card">
          {data.items.length === 0 ? <p>Không tìm thấy người dùng phù hợp.</p> : (
            <table className="adm-orders-table" aria-label="Danh sách người dùng">
              <thead><tr><th scope="col">Tài khoản</th><th scope="col">Vai trò</th><th scope="col">Thao tác</th></tr></thead>
              <tbody>
                {data.items.map((user) => {
                  const label = user.roles.includes('Marketing') ? 'Gỡ Marketing' : 'Gán Marketing'
                  return (
                    <tr key={user.id}>
                      <td className="text-break" data-label="Tài khoản"><strong>{user.fullName || user.email}</strong><small>{user.email}</small></td>
                      <td data-label="Vai trò">{user.roles.join(', ') || 'Chưa có vai trò'}</td>
                      <td data-label="Thao tác">
                        <button className="adm-button adm-button-outline" type="button" disabled={Boolean(saving)} onClick={() => void toggleMarketing(user)}>
                          {saving === user.id ? 'Đang lưu…' : label}
                        </button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          )}
          <nav className="d-flex flex-wrap align-items-center gap-2 mt-3" aria-label="Phân trang người dùng">
            <button className="adm-button adm-button-outline" type="button" disabled={Boolean(saving) || filters.page <= 1} onClick={() => setFilters({ ...filters, page: filters.page - 1 })}>Trang trước</button>
            <span>Trang {filters.page}/{totalPages} · {data.totalCount} tài khoản</span>
            <button className="adm-button adm-button-outline" type="button" disabled={Boolean(saving) || filters.page >= totalPages} onClick={() => setFilters({ ...filters, page: filters.page + 1 })}>Trang sau</button>
          </nav>
        </div>
      )}
    </section>
  )
}
