import { useRef, useState } from 'react'
import { Edit3, Plus, Trash2 } from 'lucide-react'

export default function AdminCatalogList({ label, names, onChange, products, field }) {
  const [editing, setEditing] = useState(null)
  const [name, setName] = useState('')
  const [error, setError] = useState('')
  const input = useRef(null)

  function start(value = null) {
    setEditing(value)
    setName(value ?? '')
    setError('')
    input.current?.focus()
  }

  function save(event) {
    event.preventDefault()
    const normalized = name.trim()
    if (!normalized) {
      setError(`Nhập tên ${label.toLocaleLowerCase('vi')}.`)
      return
    }
    if (names.some((item) => item !== editing && item.toLocaleLowerCase('vi') === normalized.toLocaleLowerCase('vi'))) {
      setError('Tên này đã tồn tại.')
      return
    }

    onChange(editing, normalized)
    start()
  }

  function remove(value, count) {
    if (count) {
      setError(`“${value}” đang được ${count} sản phẩm sử dụng. Hãy đổi thông tin các sản phẩm đó trước khi xóa.`)
      return
    }
    if (window.confirm(`Xóa “${value}” khỏi bản xem trước?`)) {
      onChange(value, null)
      if (editing === value) start()
      else setError('')
    }
  }

  return (
    <div className="admin-table-card">
      <div className="p-3 p-md-4">
        <h2 className="h5">{editing ? `Sửa ${label.toLocaleLowerCase('vi')}` : `Thêm ${label.toLocaleLowerCase('vi')}`}</h2>
        <form className="d-flex flex-wrap gap-2 align-items-end" onSubmit={save}>
          <label className="form-field flex-grow-1">
            <span>Tên {label.toLocaleLowerCase('vi')}</span>
            <input maxLength={120} onChange={(event) => { setName(event.target.value); setError('') }} ref={input} required value={name} />
          </label>
          <button className="button-primary" type="submit">
            {editing === null && <Plus size={16} />}
            {editing === null ? 'Thêm' : 'Lưu thay đổi'}
          </button>
          {editing && <button className="button-secondary" onClick={() => start()} type="button">Hủy</button>}
        </form>
        {error && <p className="text-danger mt-3 mb-0" role="alert">{error}</p>}
      </div>
      <div className="table-responsive">
        <table className="table align-middle mb-0">
          <thead><tr><th scope="col">{label}</th><th scope="col">Sản phẩm</th><th scope="col">Thao tác</th></tr></thead>
          <tbody>
            {names.map((item) => {
              const count = products.filter((product) => product[field] === item).length
              return (
                <tr key={item}>
                  <th className="text-break" scope="row">{item}</th>
                  <td>{count}</td>
                  <td>
                    <div className="row-actions">
                      <button aria-label={`Sửa ${item}`} onClick={() => start(item)} type="button"><Edit3 size={16} /></button>
                      <button aria-label={`Xóa ${item}`} onClick={() => remove(item, count)} type="button"><Trash2 size={16} /></button>
                    </div>
                  </td>
                </tr>
              )
            })}
            {!names.length && <tr><td colSpan={3}>Chưa có dữ liệu.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}
