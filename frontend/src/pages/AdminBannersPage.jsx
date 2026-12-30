import { useEffect, useState } from 'react'
import { apiClient } from '../api/client'
import { bannerFieldLengths, bannerImagePreview, validateBannerUpload } from '../data/bannerValidation'
import { AdminPageHeading } from '../components/AdminOrdersLayout'
import { bannerLink, deleteBanner, getBanners, reorderBanners, saveBanner, setBannerActive, uploadBannerImage } from '../services/bannerService'
import { scheduleInstant, toVietnamMinute } from '../utils/vietnamDateTime'

const preview = (value) => bannerImagePreview(value, apiClient.defaults.baseURL, window.location.href)

const blank = { title: '', subtitle: '', imageUrl: '', linkUrl: '', startsAt: '', endsAt: '', isActive: true }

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
      const problem = failure.response?.data
      const validation = Object.values(problem?.errors ?? {}).flat().join(' ')
      setError(validation || problem?.detail || 'Không thể cập nhật banner. Vui lòng thử lại.')
    } finally {
      setBusy(false)
    }
  }

  function open(banner = blank) {
    setError('')
    setEditing({
      ...blank, ...banner, subtitle: banner.subtitle ?? '', linkUrl: banner.linkUrl ?? '',
      imageUrl: banner.imagePath ?? banner.imageUrl, previewUrl: banner.imagePath ?? banner.imageUrl,
      startsAt: toVietnamMinute(banner.startsAt), endsAt: toVietnamMinute(banner.endsAt),
      originalStartsAt: banner.startsAt, originalEndsAt: banner.endsAt,
    })
  }

  const refresh = async () => setBanners(await getBanners({ admin: true }))
  function submit(event) {
    event.preventDefault()
    const { id, title, subtitle, imageUrl, linkUrl, startsAt, endsAt, isActive, sortOrder } = editing
    const link = (linkUrl ?? '').trim()
    if (!title.trim() || !preview(imageUrl?.trim()) || (link && !bannerLink(link))) {
      setError('Nhập tiêu đề và đường dẫn ảnh hợp lệ. Liên kết chỉ nhận HTTP, HTTPS hoặc đường dẫn trong cửa hàng.')
      return
    }
    const startInstant = scheduleInstant(startsAt, editing.originalStartsAt)
    const endInstant = scheduleInstant(endsAt, editing.originalEndsAt)
    if ((startsAt && !startInstant) || (endsAt && !endInstant)) {
      setError('Chọn thời điểm hợp lệ theo giờ Việt Nam.')
      return
    }
    if (startInstant && endInstant && Date.parse(startInstant) >= Date.parse(endInstant)) {
      setError('Thời điểm kết thúc phải sau thời điểm bắt đầu.')
      return
    }
    void perform(async () => {
      await saveBanner(id, {
        title: title.trim(), subtitle: (subtitle ?? '').trim() || null, imageUrl: imageUrl.trim(), linkUrl: link || null,
        startsAt: startInstant,
        endsAt: endInstant,
        isActive, sortOrder,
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
    <section className="adm-banners">
      <AdminPageHeading title="Quản lý banner" action={<button className="adm-button" disabled={!banners || busy} onClick={() => open()} type="button">Thêm banner</button>} />
      {error && <div className="alert alert-danger" role="alert">{error} <button className="btn btn-link" type="button" disabled={busy} onClick={() => { setError(''); setRetry((value) => value + 1) }}>Tải lại danh sách</button></div>}
      {!banners && !error && <p role="status">Đang tải banner…</p>}
      {editing && (
        <form className="adm-card mb-3" onSubmit={submit}>
          <h2 className="h5">{editing.id == null ? 'Thêm banner' : 'Sửa banner'}</h2>
          <fieldset disabled={busy} className="row g-3">
            {[
              ['title', 'Tiêu đề', 'text'], ['subtitle', 'Mô tả', 'text'],
              ['imageUrl', 'Đường dẫn ảnh', 'text'], ['linkUrl', 'Liên kết', 'text'],
              ['startsAt', 'Bắt đầu (giờ Việt Nam)', 'datetime-local'], ['endsAt', 'Kết thúc (giờ Việt Nam)', 'datetime-local'],
            ].map(([key, label, type]) => (
              <label className="col-12 col-md-6" key={key}>{label}
                <input className="form-control" type={type} maxLength={bannerFieldLengths[key]} value={editing[key] ?? ''} required={key === 'title' || key === 'imageUrl'} onChange={(event) => {
                  const value = event.target.value
                  setEditing((current) => ({ ...current, [key]: value, ...(key === 'imageUrl' && { previewUrl: value }) }))
                }} />
              </label>
            ))}
            <label className="col-12 col-md-6">Tải ảnh lên
              <input className="form-control" type="file" accept="image/jpeg,image/png,image/webp" onChange={(event) => {
                const file = event.target.files[0]
                event.target.value = ''
                if (!file) return
                const validation = validateBannerUpload(file)
                if (validation) {
                  setError(validation)
                  return
                }
                void perform(async () => {
                  const { path, url } = await uploadBannerImage(file)
                  const imageUrl = path ?? url
                  if (!preview(imageUrl)) {
                    setError('Máy chủ trả về đường dẫn ảnh không hợp lệ.')
                    return
                  }
                  setEditing((current) => ({ ...current, imageUrl, previewUrl: imageUrl }))
                })
              }} />
            </label>
            {preview(editing.previewUrl?.trim()) && <div><img className="adm-banner-image" src={preview(editing.previewUrl?.trim())} alt="Xem trước ảnh banner" /></div>}
            <label className="col-12 d-flex align-items-center gap-2"><input type="checkbox" checked={editing.isActive} onChange={(event) => setEditing({ ...editing, isActive: event.target.checked })} /> Hiển thị</label>
            <div className="d-flex flex-wrap gap-2"><button className="adm-button" type="submit">Lưu banner</button><button className="adm-button adm-button-outline" type="button" onClick={() => setEditing(null)}>Hủy</button></div>
          </fieldset>
        </form>
      )}
      {banners?.length === 0 && <p>Chưa có banner.</p>}
      {banners?.length > 0 && (
        <ul className="list-unstyled d-grid gap-2">
          {banners.map((banner, index) => (
            <li className="adm-card d-flex flex-wrap align-items-center justify-content-between gap-2" key={banner.id}
              draggable={!busy && !editing} onDragStart={(event) => { event.dataTransfer.setData('text/plain', String(banner.id)); setDragged(banner.id) }}
              onDragEnd={() => setDragged(null)} onDragOver={(event) => { if (dragged !== null) event.preventDefault() }}
              onDrop={(event) => { event.preventDefault(); if (dragged !== null) move(dragged, index); setDragged(null) }}>
              <div className="d-flex flex-wrap align-items-center gap-2">
                {preview(banner.imagePath ?? banner.imageUrl) && <img className="adm-banner-image" src={preview(banner.imagePath ?? banner.imageUrl)} alt="" loading="lazy" />}
                <span className="text-break">{banner.title} · {banner.isActive ? 'Đang bật' : 'Đã tắt'}</span>
              </div>
              <div className="d-flex flex-wrap gap-1">
                <button className="adm-button adm-button-outline" disabled={busy || index === 0} type="button" onClick={() => move(banner.id, index - 1)} aria-label={`Đưa ${banner.title} lên`}>↑</button>
                <button className="adm-button adm-button-outline" disabled={busy || index === banners.length - 1} type="button" onClick={() => move(banner.id, index + 1)} aria-label={`Đưa ${banner.title} xuống`}>↓</button>
                <button className="adm-button adm-button-outline" disabled={busy} type="button" onClick={() => open(banner)}>Sửa</button>
                <button className="adm-button adm-button-outline" disabled={busy} type="button" onClick={() => void perform(async () => {
                  await setBannerActive(banner.id, !banner.isActive)
                  await refresh()
                })}>{banner.isActive ? 'Tắt' : 'Bật'}</button>
                <button className="adm-button adm-button-danger" disabled={busy || Boolean(editing)} type="button" onClick={() => {
                  if (!window.confirm(`Xóa banner “${banner.title}”?`)) return
                  void perform(async () => { await deleteBanner(banner.id); await refresh() })
                }}>Xóa banner</button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
