import { useRef, useState } from 'react'
import { Edit3, Image as ImageIcon, Plus, RefreshCw, Trash2, Upload } from 'lucide-react'
import { toast } from 'react-toastify'
import { apiClient } from '../api/client'
import {
  createAdminBrand,
  createAdminCategory,
  deleteAdminBrand,
  deleteAdminCategory,
  extractAdminCatalogError,
  updateAdminBrand,
  updateAdminCategory,
  uploadSingleImage,
} from '../services/adminCatalogService'
import {
  collectDescendantCategoryIds,
  resolveAdminImagePreview,
  toStoredImagePath,
  validateImageFiles,
} from '../utils/adminCatalogHelpers'

const API_BASE_URL = apiClient.defaults.baseURL

const emptyCategoryForm = { name: '', slug: '', parentId: '', isActive: true }
const emptyBrandForm = { name: '', slug: '', logoUrl: '', logoPreviewUrl: '' }

export default function AdminCatalogList({ type, items, loading, error, onReload, onSaved }) {
  const isCategory = type === 'category'
  const label = isCategory ? 'danh mục' : 'thương hiệu'
  const labelTitle = isCategory ? 'Danh mục' : 'Thương hiệu'

  const [editingId, setEditingId] = useState(null)
  const [categoryForm, setCategoryForm] = useState(emptyCategoryForm)
  const [brandForm, setBrandForm] = useState(emptyBrandForm)
  const [formError, setFormError] = useState('')
  const [actionError, setActionError] = useState('')
  const [saving, setSaving] = useState(false)
  const [uploadingLogo, setUploadingLogo] = useState(false)
  const [confirmDeleteId, setConfirmDeleteId] = useState(null)
  const [deletingId, setDeletingId] = useState(null)
  const [failedLogoUrls, setFailedLogoUrls] = useState(() => new Set())
  const nameInputRef = useRef(null)
  const logoFileRef = useRef(null)

  function markLogoFailed(url) {
    if (!url) return
    setFailedLogoUrls((prev) => {
      if (prev.has(url)) return prev
      const next = new Set(prev)
      next.add(url)
      return next
    })
  }

  function resetForm() {
    setEditingId(null)
    setCategoryForm(emptyCategoryForm)
    setBrandForm(emptyBrandForm)
    setFormError('')
    if (logoFileRef.current) logoFileRef.current.value = ''
  }

  function startEdit(item) {
    setEditingId(item.id)
    setFormError('')
    setActionError('')
    setConfirmDeleteId(null)
    if (isCategory) {
      setCategoryForm({
        name: item.name ?? '',
        slug: item.slug ?? '',
        parentId: item.parentId ? String(item.parentId) : '',
        isActive: item.isActive !== false,
      })
    } else {
      setBrandForm({
        name: item.name ?? '',
        slug: item.slug ?? '',
        logoUrl: toStoredImagePath(item.logoUrl, API_BASE_URL),
        logoPreviewUrl: resolveAdminImagePreview(item.logoUrl, API_BASE_URL),
      })
    }
    nameInputRef.current?.focus()
  }

  async function handleLogoUpload(event) {
    const file = event.target.files?.[0]
    if (!file) return
    const check = validateImageFiles([file], { maxFiles: 1, maxBytes: 5 * 1024 * 1024 })
    if (!check.ok) {
      setFormError(check.error)
      if (logoFileRef.current) logoFileRef.current.value = ''
      return
    }
    setUploadingLogo(true)
    setFormError('')
    try {
      const uploaded = await uploadSingleImage('brands', file)
      setBrandForm((prev) => ({
        ...prev,
        logoUrl: uploaded.path || uploaded.url || '',
        logoPreviewUrl: uploaded.url || uploaded.path || '',
      }))
      toast.success('Đã tải logo thương hiệu.')
    } catch (uploadError) {
      setFormError(extractAdminCatalogError(uploadError, 'Không thể tải logo thương hiệu.'))
    } finally {
      setUploadingLogo(false)
      if (logoFileRef.current) logoFileRef.current.value = ''
    }
  }

  async function handleSubmit(event) {
    event.preventDefault()
    setFormError('')
    setActionError('')

    const name = (isCategory ? categoryForm.name : brandForm.name).trim()
    if (!name) {
      setFormError(`Vui lòng nhập tên ${label}.`)
      return
    }

    setSaving(true)
    try {
      if (isCategory) {
        const payload = {
          name,
          slug: categoryForm.slug,
          parentId: categoryForm.parentId || null,
          isActive: categoryForm.isActive,
        }
        if (editingId === null) {
          await createAdminCategory(payload)
          toast.success(`Đã thêm danh mục “${name}”.`)
        } else {
          await updateAdminCategory(editingId, payload)
          toast.success(`Đã cập nhật danh mục “${name}”.`)
        }
      } else {
        const payload = {
          name,
          slug: brandForm.slug,
          logoUrl: toStoredImagePath(brandForm.logoUrl, API_BASE_URL),
        }
        if (editingId === null) {
          await createAdminBrand(payload)
          toast.success(`Đã thêm thương hiệu “${name}”.`)
        } else {
          await updateAdminBrand(editingId, payload)
          toast.success(`Đã cập nhật thương hiệu “${name}”.`)
        }
      }
      resetForm()
      onSaved?.()
    } catch (submitError) {
      setFormError(extractAdminCatalogError(submitError, `Không thể lưu ${label}.`))
    } finally {
      setSaving(false)
    }
  }

  async function handleConfirmDelete(item) {
    setActionError('')
    setDeletingId(item.id)
    try {
      if (isCategory) {
        await deleteAdminCategory(item.id)
      } else {
        await deleteAdminBrand(item.id)
      }
      toast.info(`Đã xóa ${label} “${item.name}”.`)
      setConfirmDeleteId(null)
      if (editingId === item.id) resetForm()
      onSaved?.()
    } catch (deleteError) {
      setActionError(extractAdminCatalogError(deleteError, `Không thể xóa ${label}.`))
      setConfirmDeleteId(null)
    } finally {
      setDeletingId(null)
    }
  }

  const excludedParentIds = isCategory && editingId !== null
    ? collectDescendantCategoryIds(items, editingId)
    : new Set()
  const parentOptions = isCategory
    ? items.filter((item) => !excludedParentIds.has(Number(item.id)))
    : []

  return (
    <div className="admin-table-card adm-catalog-card">
      <div className="p-3 p-md-4 adm-catalog-form-section">
        <div className="adm-catalog-form-head">
          <h2 className="h5 mb-0">{editingId !== null ? `Sửa ${label}` : `Thêm ${label} mới`}</h2>
          {onReload && (
            <button className="button-secondary adm-inline-btn" disabled={loading} onClick={onReload} type="button">
              <RefreshCw size={14} aria-hidden="true" /> Làm mới
            </button>
          )}
        </div>

        <form className="adm-catalog-form" onSubmit={handleSubmit}>
          <div className="adm-catalog-form-grid">
            <label className="form-field">
              <span>Tên {label} *</span>
              <input
                maxLength={100}
                onChange={(event) => {
                  const value = event.target.value
                  if (isCategory) setCategoryForm((prev) => ({ ...prev, name: value }))
                  else setBrandForm((prev) => ({ ...prev, name: value }))
                  setFormError('')
                }}
                placeholder={isCategory ? 'Ví dụ: Điện thoại' : 'Ví dụ: Apple'}
                ref={nameInputRef}
                required
                value={isCategory ? categoryForm.name : brandForm.name}
              />
            </label>

            <label className="form-field">
              <span>Slug (tùy chọn)</span>
              <input
                maxLength={120}
                onChange={(event) => {
                  const value = event.target.value
                  if (isCategory) setCategoryForm((prev) => ({ ...prev, slug: value }))
                  else setBrandForm((prev) => ({ ...prev, slug: value }))
                  setFormError('')
                }}
                placeholder="Bỏ trống để tự tạo từ tên"
                value={isCategory ? categoryForm.slug : brandForm.slug}
              />
            </label>

            {isCategory ? (
              <>
                <label className="form-field">
                  <span>Danh mục cha</span>
                  <select
                    onChange={(event) => setCategoryForm((prev) => ({ ...prev, parentId: event.target.value }))}
                    value={categoryForm.parentId}
                  >
                    <option value="">Danh mục gốc</option>
                    {parentOptions.map((option) => (
                      <option key={option.id} value={option.id}>
                        {option.parentName ? `${option.parentName} / ${option.name}` : option.name}
                      </option>
                    ))}
                  </select>
                </label>

                <label className="adm-check-field">
                  <input
                    checked={categoryForm.isActive}
                    onChange={(event) => setCategoryForm((prev) => ({ ...prev, isActive: event.target.checked }))}
                    type="checkbox"
                  />
                  <span>Hiển thị trên cửa hàng</span>
                </label>
              </>
            ) : (
              <div className="adm-logo-field form-field">
                <span>Logo thương hiệu</span>
                <div className="adm-logo-controls">
                  {brandForm.logoPreviewUrl && !failedLogoUrls.has(brandForm.logoPreviewUrl) ? (
                    <img
                      alt=""
                      className="adm-logo-preview"
                      onError={() => markLogoFailed(brandForm.logoPreviewUrl)}
                      src={brandForm.logoPreviewUrl}
                    />
                  ) : (
                    <span className="adm-logo-preview is-empty" aria-hidden="true">
                      <ImageIcon size={16} />
                    </span>
                  )}
                  <input
                    maxLength={500}
                    onChange={(event) => {
                      const value = event.target.value
                      setBrandForm((prev) => ({
                        ...prev,
                        logoUrl: value,
                        logoPreviewUrl: resolveAdminImagePreview(value, API_BASE_URL),
                      }))
                    }}
                    placeholder="Dán URL hoặc tải ảnh từ máy"
                    value={brandForm.logoUrl}
                  />
                  <label className={`button-secondary adm-upload-btn ${uploadingLogo ? 'is-disabled' : ''}`}>
                    <Upload size={14} aria-hidden="true" />
                    <span>{uploadingLogo ? 'Đang tải…' : 'Tải ảnh'}</span>
                    <input
                      accept="image/jpeg,image/png,image/webp"
                      disabled={uploadingLogo}
                      hidden
                      onChange={handleLogoUpload}
                      ref={logoFileRef}
                      type="file"
                    />
                  </label>
                </div>
              </div>
            )}
          </div>

          <div className="adm-catalog-form-actions">
            <button className="button-primary" disabled={saving || uploadingLogo} type="submit">
              {editingId === null && <Plus size={16} aria-hidden="true" />}
              <span>{saving ? 'Đang lưu…' : editingId === null ? `Thêm ${label}` : 'Lưu thay đổi'}</span>
            </button>
            {editingId !== null && (
              <button className="button-secondary" disabled={saving} onClick={resetForm} type="button">
                Hủy sửa
              </button>
            )}
          </div>
        </form>

        {formError && <p className="adm-form-alert mt-3 mb-0" role="alert">{formError}</p>}
      </div>

      {actionError && (
        <div className="px-3 px-md-4 pt-3">
          <p className="adm-form-alert mb-0" role="alert">{actionError}</p>
        </div>
      )}

      {error && (
        <div className="p-3 p-md-4" role="alert">
          <p className="adm-form-alert mb-2">{error}</p>
          {onReload && (
            <button className="button-secondary adm-inline-btn" onClick={onReload} type="button">
              <RefreshCw size={14} aria-hidden="true" /> Thử lại
            </button>
          )}
        </div>
      )}

      <div className="table-responsive">
        <table className="table align-middle mb-0 adm-catalog-table">
          <thead>
            <tr>
              <th scope="col">{labelTitle}</th>
              {isCategory && <th scope="col">Danh mục cha</th>}
              {isCategory && <th scope="col">Trạng thái</th>}
              <th scope="col">Số lượng</th>
              <th className="text-end" scope="col">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {loading && !items.length ? (
              <tr>
                <td colSpan={isCategory ? 5 : 3}>
                  <span role="status">Đang tải {label}…</span>
                </td>
              </tr>
            ) : !items.length ? (
              <tr>
                <td colSpan={isCategory ? 5 : 3}>Chưa có {label} nào trên hệ thống.</td>
              </tr>
            ) : (
              items.map((item) => (
                <tr key={item.id}>
                  <td>
                    <div className="adm-catalog-name-cell">
                      {!isCategory && (
                        item.logoUrl && !failedLogoUrls.has(item.logoUrl) ? (
                          <img
                            alt=""
                            className="adm-table-logo"
                            onError={() => markLogoFailed(item.logoUrl)}
                            src={item.logoUrl}
                          />
                        ) : (
                          <span className="adm-table-logo is-empty" aria-hidden="true">
                            <ImageIcon size={14} />
                          </span>
                        )
                      )}
                      <div>
                        <strong className="text-break">{item.name}</strong>
                        <span className="product-sku d-block">{item.slug}</span>
                      </div>
                    </div>
                  </td>
                  {isCategory && <td>{item.parentName || 'Danh mục gốc'}</td>}
                  {isCategory && (
                    <td>
                      <span className={`status-pill ${item.isActive ? 'status-live' : 'status-hidden'}`}>
                        <span />
                        {item.isActive ? 'Đang hiện' : 'Đang ẩn'}
                      </span>
                    </td>
                  )}
                  <td>
                    <span>{item.productCount ?? 0} sản phẩm</span>
                    {isCategory && (item.childCount ?? 0) > 0 && (
                      <small className="d-block text-muted">{item.childCount} danh mục con</small>
                    )}
                  </td>
                  <td className="text-end">
                    {confirmDeleteId === item.id ? (
                      <div className="adm-inline-confirm justify-content-end">
                        <button
                          className="adm-btn-danger-sm"
                          disabled={deletingId === item.id}
                          onClick={() => handleConfirmDelete(item)}
                          type="button"
                        >
                          {deletingId === item.id ? 'Đang xóa…' : 'Xác nhận xóa'}
                        </button>
                        <button
                          className="adm-btn-cancel-sm"
                          disabled={deletingId === item.id}
                          onClick={() => setConfirmDeleteId(null)}
                          type="button"
                        >
                          Hủy
                        </button>
                      </div>
                    ) : (
                      <div className="row-actions justify-content-end">
                        <button
                          aria-label={`Sửa ${item.name}`}
                          onClick={() => startEdit(item)}
                          title={`Sửa ${item.name}`}
                          type="button"
                        >
                          <Edit3 size={16} />
                        </button>
                        <button
                          aria-label={`Xóa ${item.name}`}
                          onClick={() => {
                            setConfirmDeleteId(item.id)
                            setActionError('')
                          }}
                          title={`Xóa ${item.name}`}
                          type="button"
                        >
                          <Trash2 size={16} />
                        </button>
                      </div>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </div>
  )
}
