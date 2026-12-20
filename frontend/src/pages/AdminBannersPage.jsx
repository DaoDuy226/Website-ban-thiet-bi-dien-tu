import { useEffect, useState } from 'react'
import { AdminPageHeading } from '../components/AdminOrdersLayout'
import { bannerLink, getBanners, reorderBanners, saveBanner, uploadBannerImage } from '../services/bannerService'

const blank = { title: '', subtitle: '', imageUrl: '', linkUrl: '', startsAt: '', endsAt: '', isActive: true }

const localDate = (value) => {
  if (!value) return ''
  const date = new Date(value)
  return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
}

export default function AdminBannersPage() {
  const [banners, setBanners] = useState(null)
  const [editing, setEditing] = useState(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const [dragged, setDragged] = useState(null)

  useEffect(() => {
    const controller = new AbortController()
    getBanners({ admin: true, signal: controller.signal })
      .then((items) => { if (!controller.signal.aborted) setBanners(items) })
      .catch(() => { if (!controller.signal.aborted) setError('Không thể tải danh sách banner.') })
    return () => controller.abort()
  }, [retry])

  async function perform(operation) {
    if (busy) return
    setBusy(true)
    setError('')
    try {
      await operation()
    } catch (failure) {
      setError(failure.response?.data?.detail || 'Không thể cập nhật banner. Vui lòng thử lại.')
    } finally {
      setBusy(false)
    }
  }

  function open(banner = blank) {
    setEditing({ ...blank, ...banner, startsAt: localDate(banner.startsAt), endsAt: localDate(banner.endsAt) })
  }

  const refresh = async () => setBanners(await getBanners({ admin: true }))
  function submit(event) {
    event.preventDefault()
    const { id, title, subtitle, imageUrl, linkUrl, startsAt, endsAt, isActive, sortOrder } = editing
    if (!title.trim() || !bannerLink(imageUrl) || (linkUrl.trim() && !bannerLink(linkUrl))) {
      setError('Nhập tiêu đề và đường dẫn ảnh hợp lệ. Liên kết chỉ nhận HTTP, HTTPS hoặc đường dẫn trong cửa hàng.')
      return
    }
    if (startsAt && endsAt && startsAt > endsAt) {
      setError('Thời điểm kết thúc phải bằng hoặc sau thời điểm bắt đầu.')
      return
    }
    void perform(async () => {
      await saveBanner(id, {
        title: title.trim(), subtitle: subtitle.trim(), imageUrl, linkUrl: linkUrl.trim() || null,
        startsAt: startsAt ? new Date(startsAt).toISOString() : null,
        endsAt: endsAt ? new Date(endsAt).toISOString() : null,
        isActive, sortOrder: sortOrder ?? Math.max(-1, ...banners.map((item) => item.sortOrder)) + 1,
      })
      setEditing(null)
      await refresh()
    })
  }

  function move(id, target) {
    const from = banners.findIndex((item) => item.id === id)
    if (from < 0 || target < 0 || target >= banners.length || from === target) return
    const reordered = [...banners]
    reordered.splice(target, 0, reordered.splice(from, 1)[0])
    void perform(async () => {
      await reorderBanners(reordered)
      await refresh()
    })
  }

  return (
    <section>
      <AdminPageHeading title="Quản lý banner" action={<button className="btn btn-primary" disabled={!banners || busy} onClick={() => open()} type="button">Thêm banner</button>} />
      {error && <div className="alert alert-danger" role="alert">{error} <button className="btn btn-link" type="button" disabled={busy} onClick={() => { setError(''); setRetry((value) => value + 1) }}>Tải lại danh sách</button></div>}
      {!banners && !error && <p role="status">Đang tải banner…</p>}
      {editing && (
        <form className="card p-3 mb-3" onSubmit={submit}>
          <h2 className="h5">{editing.id == null ? 'Thêm banner' : 'Sửa banner'}</h2>
          <fieldset disabled={busy} className="row g-3">
            {[
              ['title', 'Tiêu đề', 'text'], ['subtitle', 'Mô tả', 'text'],
              ['imageUrl', 'Đường dẫn ảnh', 'text'], ['linkUrl', 'Liên kết', 'text'],
              ['startsAt', 'Bắt đầu', 'datetime-local'], ['endsAt', 'Kết thúc', 'datetime-local'],
            ].map(([key, label, type]) => (
              <label className="col-12 col-md-6" key={key}>{label}
                <input className="form-control" type={type} value={editing[key] ?? ''} required={key === 'title' || key === 'imageUrl'} onChange={(event) => setEditing({ ...editing, [key]: event.target.value })} />
              </label>
            ))}
            <label className="col-12 col-md-6">Tải ảnh lên
              <input className="form-control" type="file" accept="image/jpeg,image/png,image/webp" onChange={(event) => {
                const file = event.target.files[0]
                if (file) void perform(async () => {
                  const url = await uploadBannerImage(file)
                  if (!bannerLink(url)) throw new Error('Invalid image URL')
                  setEditing((current) => ({ ...current, imageUrl: url }))
                })
              }} />
            </label>
            <label className="col-12"><input type="checkbox" checked={editing.isActive} onChange={(event) => setEditing({ ...editing, isActive: event.target.checked })} /> Hiển thị</label>
            <div className="d-flex flex-wrap gap-2"><button className="btn btn-primary" type="submit">Lưu banner</button><button className="btn btn-outline-secondary" type="button" onClick={() => setEditing(null)}>Hủy</button></div>
          </fieldset>
        </form>
      )}
      {banners?.length === 0 && <p>Chưa có banner.</p>}
      {banners?.length > 0 && (
        <ul className="list-group">
          {banners.map((banner, index) => (
            <li className="list-group-item d-flex flex-wrap justify-content-between gap-2" key={banner.id}
              draggable={!busy && !editing} onDragStart={(event) => { event.dataTransfer.setData('text/plain', String(banner.id)); setDragged(banner.id) }}
              onDragEnd={() => setDragged(null)} onDragOver={(event) => { if (dragged !== null) event.preventDefault() }}
              onDrop={(event) => { event.preventDefault(); if (dragged !== null) move(dragged, index); setDragged(null) }}>
              <span className="text-break">{banner.title} · {banner.isActive ? 'Đang bật' : 'Đã tắt'}</span>
              <div className="d-flex flex-wrap gap-1">
                <button className="btn btn-sm btn-outline-secondary" disabled={busy || index === 0} type="button" onClick={() => move(banner.id, index - 1)} aria-label={`Đưa ${banner.title} lên`}>↑</button>
                <button className="btn btn-sm btn-outline-secondary" disabled={busy || index === banners.length - 1} type="button" onClick={() => move(banner.id, index + 1)} aria-label={`Đưa ${banner.title} xuống`}>↓</button>
                <button className="btn btn-sm btn-outline-primary" disabled={busy} type="button" onClick={() => open(banner)}>Sửa</button>
                <button className="btn btn-sm btn-outline-secondary" disabled={busy} type="button" onClick={() => void perform(async () => {
                  const { id, ...fields } = banner
                  await saveBanner(id, { ...fields, isActive: !banner.isActive })
                  await refresh()
                })}>{banner.isActive ? 'Tắt' : 'Bật'}</button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
