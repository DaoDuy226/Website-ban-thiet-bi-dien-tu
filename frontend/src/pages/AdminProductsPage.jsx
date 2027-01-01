import { useCallback, useEffect, useRef, useState } from 'react'
import { Box, Edit3, Image as ImageIcon, Plus, RefreshCw, Search, Star, Trash2, Upload, X } from 'lucide-react'
import { toast } from 'react-toastify'
import { apiClient } from '../api/client'
import AdminCatalogList from '../components/AdminCatalogList'
import {
  addAdminVariant,
  createAdminProduct,
  deleteAdminProduct,
  deleteAdminVariant,
  deleteProductImage,
  extractAdminCatalogError,
  fetchAdminBrands,
  fetchAdminCategories,
  fetchAdminProductDetail,
  fetchAdminProducts,
  setProductThumbnail,
  updateAdminProduct,
  updateAdminProductStatus,
  updateAdminVariant,
  uploadProductImages,
  uploadSingleImage,
} from '../services/adminCatalogService'
import {
  resolveAdminImagePreview,
  sameImageReference,
  specsObjectToRows,
  toStoredImagePath,
  validateAndSerializeSpecRows,
  validateImageFiles,
} from '../utils/adminCatalogHelpers'
import { formatVnd } from '../utils/formatters'
import { dimensionsToForm, validateAndSerializeDimensions } from '../utils/productDimensions'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'
import '../styles/adminProducts.css'

const API_BASE_URL = apiClient.defaults.baseURL

const PAGE_SIZE = 15
const catalogTabs = { product: 'Sản phẩm', category: 'Danh mục', brand: 'Hãng' }

function makeEmptyVariantDraft() {
  return {
    localKey: `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
    name: '',
    sku: '',
    color: '',
    storage: '',
    price: '',
    originalPrice: '',
    stockQuantity: '0',
    imageUrl: '',
    imagePreviewUrl: '',
    isActive: true,
  }
}

function makeEmptyProductForm(categories = [], brands = []) {
  return {
    name: '',
    slug: '',
    categoryId: categories[0] ? String(categories[0].id) : '',
    brandId: brands[0] ? String(brands[0].id) : '',
    shortDescription: '',
    description: '',
    thumbnailUrl: '',
    isActive: true,
    specs: [],
    dimensions: {},
    variants: [makeEmptyVariantDraft()],
  }
}

function buildVariantPayload(draft) {
  const rawOriginal = String(draft.originalPrice ?? '').trim()
  return {
    name: String(draft.name ?? '').trim(),
    sku: String(draft.sku ?? '').trim(),
    color: String(draft.color ?? '').trim() || null,
    storage: String(draft.storage ?? '').trim() || null,
    price: Number(draft.price),
    originalPrice: rawOriginal === '' ? null : Number(rawOriginal),
    stockQuantity: Number(draft.stockQuantity),
    imageUrl: toStoredImagePath(draft.imageUrl, API_BASE_URL) || null,
    isActive: Boolean(draft.isActive),
  }
}

function formatPriceRange(minPrice, maxPrice) {
  const min = Number(minPrice ?? 0)
  const max = Number(maxPrice ?? 0)
  if (!max || min === max) return formatVnd(min)
  return `${formatVnd(min)} – ${formatVnd(max)}`
}

function SpecsEditor({ rows, onChange }) {
  function updateRow(localKey, field, value) {
    onChange(rows.map((row) => (row.localKey === localKey ? { ...row, [field]: value } : row)))
  }

  function removeRow(localKey) {
    onChange(rows.filter((row) => row.localKey !== localKey))
  }

  function addRow() {
    onChange([
      ...rows,
      {
        localKey: `spec-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
        key: '',
        value: '',
        valueType: 'string',
      },
    ])
  }

  return (
    <div className="adm-spec-editor">
      <div className="adm-spec-editor-head">
        <span>Thông số kỹ thuật (key / value)</span>
        <button className="button-secondary adm-inline-btn" onClick={addRow} type="button">
          <Plus size={14} aria-hidden="true" /> Thêm thông số
        </button>
      </div>
      {!rows.length ? (
        <small className="text-muted">Chưa có thông số. Bạn có thể thêm ví dụ: <code>RAM</code> / <code>8 GB</code>.</small>
      ) : (
        rows.map((row) => (
          <div className="adm-spec-row" key={row.localKey}>
            <input
              aria-label="Tên thông số"
              onChange={(event) => updateRow(row.localKey, 'key', event.target.value)}
              placeholder="Tên (ví dụ: RAM)"
              value={row.key}
            />
            <input
              aria-label="Giá trị thông số"
              onChange={(event) => updateRow(row.localKey, 'value', event.target.value)}
              placeholder={row.valueType === 'json' ? 'JSON hợp lệ (ví dụ: ["5G", "Wi-Fi 7"])' : 'Giá trị (ví dụ: 8 GB)'}
              title={row.valueType && row.valueType !== 'string' ? `Kiểu dữ liệu gốc: ${row.valueType.toUpperCase()}` : undefined}
              value={row.value}
            />
            <button
              aria-label="Xóa dòng thông số"
              className="adm-btn-cancel-sm"
              onClick={() => removeRow(row.localKey)}
              type="button"
            >
              <Trash2 size={14} />
            </button>
          </div>
        ))
      )}
    </div>
  )
}

function VariantFields({ draft, onChange, onUploadImage, uploading }) {
  return (
    <div className="adm-variant-draft-grid">
      <label className="form-field">
        <span>Tên biến thể *</span>
        <input
          maxLength={150}
          onChange={(event) => onChange('name', event.target.value)}
          placeholder="Titan Tự Nhiên 256GB"
          required
          value={draft.name}
        />
      </label>
      <label className="form-field">
        <span>Mã SKU *</span>
        <input
          maxLength={64}
          onChange={(event) => onChange('sku', event.target.value)}
          placeholder="IP16PM-256-TN"
          required
          value={draft.sku}
        />
      </label>
      <label className="form-field">
        <span>Màu sắc</span>
        <input
          maxLength={50}
          onChange={(event) => onChange('color', event.target.value)}
          placeholder="Titan Tự Nhiên"
          value={draft.color}
        />
      </label>
      <label className="form-field">
        <span>Dung lượng</span>
        <input
          maxLength={50}
          onChange={(event) => onChange('storage', event.target.value)}
          placeholder="256 GB"
          value={draft.storage}
        />
      </label>
      <label className="form-field">
        <span>Giá bán (₫) *</span>
        <input
          min={0}
          onChange={(event) => onChange('price', event.target.value)}
          required
          step={1}
          type="number"
          value={draft.price}
        />
      </label>
      <label className="form-field">
        <span>Giá gốc (₫, tùy chọn)</span>
        <input
          min={0}
          onChange={(event) => onChange('originalPrice', event.target.value)}
          placeholder="Để trống nếu không giảm"
          step={1}
          type="number"
          value={draft.originalPrice}
        />
      </label>
      <label className="form-field">
        <span>Tồn kho *</span>
        <input
          min={0}
          onChange={(event) => onChange('stockQuantity', event.target.value)}
          required
          step={1}
          type="number"
          value={draft.stockQuantity}
        />
      </label>
      <div className="form-field adm-variant-image-field">
        <span>Ảnh biến thể</span>
        <div className="adm-logo-controls">
          {draft.imagePreviewUrl ? (
            <img
              alt=""
              className="adm-logo-preview"
              onError={(event) => {
                event.currentTarget.onerror = null
                event.currentTarget.src = PRODUCT_FALLBACK_SVG
              }}
              src={draft.imagePreviewUrl}
            />
          ) : (
            <span className="adm-logo-preview is-empty" aria-hidden="true">
              <ImageIcon size={16} />
            </span>
          )}
          <input
            maxLength={500}
            onChange={(event) => {
              onChange('imageUrl', event.target.value)
              onChange('imagePreviewUrl', resolveAdminImagePreview(event.target.value, API_BASE_URL))
            }}
            placeholder="URL hoặc tải ảnh lên"
            value={draft.imageUrl}
          />
          <label className={`button-secondary adm-upload-btn ${uploading ? 'is-disabled' : ''}`}>
            <Upload size={14} aria-hidden="true" />
            <span>{uploading ? 'Đang tải…' : 'Tải ảnh'}</span>
            <input
              accept="image/jpeg,image/png,image/webp"
              disabled={uploading}
              hidden
              onChange={(event) => {
                const file = event.target.files?.[0]
                if (file) onUploadImage(file)
                event.target.value = ''
              }}
              type="file"
            />
          </label>
        </div>
      </div>
      <label className="adm-check-field">
        <input
          checked={draft.isActive}
          onChange={(event) => onChange('isActive', event.target.checked)}
          type="checkbox"
        />
        <span>Biến thể đang bán</span>
      </label>
    </div>
  )
}

function AdminProductsPage() {
  const [activeTab, setActiveTab] = useState('product')

  // Danh mục & thương hiệu (dùng chung cho tab Danh mục/Hãng và dropdown sản phẩm)
  const [catalogTick, setCatalogTick] = useState(0)
  const [catalogState, setCatalogState] = useState({
    tick: -1,
    categories: [],
    brands: [],
    error: '',
  })

  // Danh sách sản phẩm
  const [searchInput, setSearchInput] = useState('')
  const [filters, setFilters] = useState({ q: '', categoryId: '', brandId: '', isActive: 'all', page: 1 })
  const [productsTick, setProductsTick] = useState(0)
  const [productsState, setProductsState] = useState(null)
  const [tableError, setTableError] = useState('')
  const [togglingId, setTogglingId] = useState(null)
  const [confirmDeleteId, setConfirmDeleteId] = useState(null)
  const [deletingProductId, setDeletingProductId] = useState(null)

  // Modal tạo / sửa sản phẩm
  const [modalMode, setModalMode] = useState(null) // null | 'create' | 'edit'
  const [modalTab, setModalTab] = useState('info') // 'info' | 'variants' | 'images'
  const [modalLoading, setModalLoading] = useState(false)
  const [modalError, setModalError] = useState('')
  const [savingProduct, setSavingProduct] = useState(false)
  const [form, setForm] = useState(() => makeEmptyProductForm())
  const [editingDetail, setEditingDetail] = useState(null)
  const [editingProductId, setEditingProductId] = useState(null)
  const [uploadingDraftKey, setUploadingDraftKey] = useState(null)
  const modalRequestRef = useRef({ id: 0, controller: null })
  const modalOpenRef = useRef(false)

  // Biến thể trong chế độ sửa
  const [variantFormOpen, setVariantFormOpen] = useState(false)
  const [editingVariantId, setEditingVariantId] = useState(null)
  const [variantDraft, setVariantDraft] = useState(() => makeEmptyVariantDraft())
  const [variantError, setVariantError] = useState('')
  const [savingVariant, setSavingVariant] = useState(false)
  const [uploadingVariantImg, setUploadingVariantImg] = useState(false)
  const [confirmDeleteVariantId, setConfirmDeleteVariantId] = useState(null)
  const [deletingVariantId, setDeletingVariantId] = useState(null)

  // Thư viện ảnh trong chế độ sửa
  const [imageError, setImageError] = useState('')
  const [uploadingGallery, setUploadingGallery] = useState(false)
  const [busyImageId, setBusyImageId] = useState(null)
  const [confirmDeleteImageId, setConfirmDeleteImageId] = useState(null)

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([fetchAdminCategories(controller.signal), fetchAdminBrands(controller.signal)])
      .then(([categories, brands]) => {
        if (!controller.signal.aborted) {
          setCatalogState({ tick: catalogTick, categories, brands, error: '' })
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setCatalogState((prev) => ({
            tick: catalogTick,
            categories: prev.categories,
            brands: prev.brands,
            error: extractAdminCatalogError(error, 'Không thể tải danh mục và thương hiệu.'),
          }))
        }
      })
    return () => controller.abort()
  }, [catalogTick])

  useEffect(() => {
    const controller = new AbortController()
    const requestKey = `${filters.q}|${filters.categoryId}|${filters.brandId}|${filters.isActive}|${filters.page}|${productsTick}`
    fetchAdminProducts(
      {
        q: filters.q,
        categoryId: filters.categoryId,
        brandId: filters.brandId,
        isActive: filters.isActive,
        page: filters.page,
        pageSize: PAGE_SIZE,
      },
      controller.signal,
    )
      .then((data) => {
        if (!controller.signal.aborted) {
          setProductsState({ key: requestKey, ...data, error: '' })
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setProductsState({
            key: requestKey,
            page: filters.page,
            pageSize: PAGE_SIZE,
            totalCount: 0,
            totalPages: 1,
            items: [],
            error: extractAdminCatalogError(error, 'Không thể tải danh sách sản phẩm.'),
          })
        }
      })
    return () => controller.abort()
  }, [filters, productsTick])

  const isModalBusy =
    savingProduct ||
    savingVariant ||
    uploadingGallery ||
    uploadingVariantImg ||
    Boolean(uploadingDraftKey) ||
    Boolean(deletingVariantId) ||
    Boolean(busyImageId)

  useEffect(() => {
    modalOpenRef.current = Boolean(modalMode)
  }, [modalMode])

  useEffect(() => () => {
    modalRequestRef.current.controller?.abort()
  }, [])

  const closeModal = useCallback(() => {
    if (isModalBusy) return
    modalRequestRef.current.controller?.abort()
    modalRequestRef.current.id += 1
    setModalMode(null)
    setEditingDetail(null)
    setEditingProductId(null)
    setModalLoading(false)
    setModalError('')
    setVariantError('')
    setImageError('')
    setVariantFormOpen(false)
  }, [isModalBusy])

  useEffect(() => {
    if (!modalMode) return undefined
    function handleKeyDown(event) {
      if (event.key === 'Escape' && !isModalBusy) closeModal()
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [modalMode, isModalBusy, closeModal])

  const categories = catalogState.categories
  const brands = catalogState.brands
  const catalogLoading = catalogState.tick !== catalogTick

  const currentRequestKey = `${filters.q}|${filters.categoryId}|${filters.brandId}|${filters.isActive}|${filters.page}|${productsTick}`
  const productsLoading = !productsState || productsState.key !== currentRequestKey
  const products = productsState?.items ?? []
  const totalCount = productsState?.totalCount ?? 0
  const totalPages = productsState?.totalPages ?? 1
  const productsError = productsState?.error ?? ''
  const activeOnPage = products.filter((item) => item.isActive).length
  const stockOnPage = products.reduce((sum, item) => sum + Number(item.totalStock ?? 0), 0)

  function reloadProducts() {
    setProductsTick((tick) => tick + 1)
  }

  function reloadCatalog() {
    setCatalogTick((tick) => tick + 1)
  }

  function hydrateEditDetail(detail) {
    setEditingDetail(detail)
    setEditingProductId(detail.id)
    setForm({
      name: detail.name ?? '',
      slug: detail.slug ?? '',
      categoryId: String(detail.categoryId ?? ''),
      brandId: String(detail.brandId ?? ''),
      shortDescription: detail.shortDescription ?? '',
      description: detail.description ?? '',
      thumbnailUrl: toStoredImagePath(detail.thumbnailUrl, API_BASE_URL),
      isActive: Boolean(detail.isActive),
      specs: specsObjectToRows(detail.specifications),
      dimensions: dimensionsToForm(detail.dimensions),
      variants: [],
    })
  }

  function openCreateModal() {
    modalRequestRef.current.controller?.abort()
    modalRequestRef.current.id += 1
    setModalMode('create')
    setModalTab('info')
    setEditingDetail(null)
    setEditingProductId(null)
    setModalLoading(false)
    setModalError('')
    setVariantError('')
    setImageError('')
    setVariantFormOpen(false)
    setForm(makeEmptyProductForm(categories, brands))
  }

  async function openEditModal(productId, targetTab = 'info') {
    modalRequestRef.current.controller?.abort()
    const requestId = modalRequestRef.current.id + 1
    const controller = new AbortController()
    modalRequestRef.current = { id: requestId, controller }

    setModalMode('edit')
    setModalTab(targetTab)
    setEditingProductId(productId)
    setEditingDetail(null)
    setModalLoading(true)
    setModalError('')
    setVariantError('')
    setImageError('')
    setVariantFormOpen(false)
    setEditingVariantId(null)
    setConfirmDeleteVariantId(null)
    setConfirmDeleteImageId(null)
    try {
      const detail = await fetchAdminProductDetail(productId, controller.signal)
      if (controller.signal.aborted || modalRequestRef.current.id !== requestId) return
      hydrateEditDetail(detail)
    } catch (error) {
      if (
        controller.signal.aborted ||
        modalRequestRef.current.id !== requestId ||
        error?.name === 'CanceledError' ||
        error?.code === 'ERR_CANCELED'
      ) {
        return
      }
      setModalError(extractAdminCatalogError(error, 'Không thể tải chi tiết sản phẩm.'))
    } finally {
      if (modalRequestRef.current.id === requestId) {
        setModalLoading(false)
      }
    }
  }

  async function refreshEditingDetailSafe(productId, setErrorFn) {
    try {
      const detail = await fetchAdminProductDetail(productId)
      if (modalOpenRef.current) {
        hydrateEditDetail(detail)
      }
      reloadProducts()
    } catch (error) {
      reloadProducts()
      setErrorFn(
        `Đã lưu thay đổi nhưng chưa thể tải lại chi tiết sản phẩm mới nhất. (${extractAdminCatalogError(error, 'Vui lòng thử tải lại.')})`,
      )
    }
  }

  function handleSearchSubmit(event) {
    event.preventDefault()
    setFilters((prev) => ({ ...prev, q: searchInput.trim(), page: 1 }))
  }

  async function handleToggleProductStatus(product) {
    setTableError('')
    setTogglingId(product.id)
    try {
      await updateAdminProductStatus(product.id, !product.isActive)
      toast.success(
        !product.isActive ? `Đã hiện sản phẩm “${product.name}”.` : `Đã ẩn sản phẩm “${product.name}”.`,
      )
      reloadProducts()
    } catch (error) {
      setTableError(extractAdminCatalogError(error, 'Không thể cập nhật trạng thái sản phẩm.'))
    } finally {
      setTogglingId(null)
    }
  }

  async function handleDeleteProduct(product) {
    setTableError('')
    setDeletingProductId(product.id)
    try {
      await deleteAdminProduct(product.id)
      toast.info(`Đã xóa sản phẩm “${product.name}”.`)
      setConfirmDeleteId(null)
      if (products.length <= 1 && filters.page > 1) {
        setFilters((prev) => ({ ...prev, page: prev.page - 1 }))
      } else {
        reloadProducts()
      }
    } catch (error) {
      setTableError(extractAdminCatalogError(error, 'Không thể xóa sản phẩm.'))
      setConfirmDeleteId(null)
    } finally {
      setDeletingProductId(null)
    }
  }

  // ===================== TẠO / SỬA SẢN PHẨM =====================

  function updateDraftVariant(localKey, field, value) {
    setForm((prev) => ({
      ...prev,
      variants: prev.variants.map((item) => (item.localKey === localKey ? { ...item, [field]: value } : item)),
    }))
  }

  async function handleUploadDraftVariantImage(localKey, file) {
    setUploadingDraftKey(localKey)
    setModalError('')
    try {
      const uploaded = await uploadSingleImage('variants', file)
      setForm((prev) => ({
        ...prev,
        variants: prev.variants.map((item) =>
          item.localKey === localKey
            ? { ...item, imageUrl: uploaded.path || uploaded.url || '', imagePreviewUrl: uploaded.url || uploaded.path || '' }
            : item,
        ),
      }))
      toast.success('Đã tải ảnh biến thể.')
    } catch (error) {
      setModalError(extractAdminCatalogError(error, 'Không thể tải ảnh biến thể.'))
    } finally {
      setUploadingDraftKey(null)
    }
  }

  async function handleSubmitProduct(event) {
    event.preventDefault()
    setModalError('')

    const name = form.name.trim()
    if (!name) {
      setModalError('Vui lòng nhập tên sản phẩm.')
      return
    }
    if (!form.categoryId || !form.brandId) {
      setModalError('Vui lòng chọn đầy đủ danh mục và thương hiệu.')
      return
    }

    const specValidation = validateAndSerializeSpecRows(form.specs)
    if (!specValidation.ok) {
      setModalError(specValidation.error)
      return
    }

    const dimensionValidation = validateAndSerializeDimensions(form.dimensions)
    if (!dimensionValidation.ok) {
      setModalError(dimensionValidation.error)
      return
    }

    const basePayload = {
      name,
      slug: form.slug.trim() || null,
      categoryId: Number(form.categoryId),
      brandId: Number(form.brandId),
      shortDescription: form.shortDescription.trim() || null,
      description: form.description.trim() || null,
      specifications: specValidation.specifications,
      dimensions: dimensionValidation.dimensions,
      thumbnailUrl: toStoredImagePath(form.thumbnailUrl, API_BASE_URL) || null,
      isActive: Boolean(form.isActive),
    }

    if (modalMode === 'create') {
      if (!form.variants.length) {
        setModalError('Sản phẩm cần ít nhất một biến thể.')
        return
      }
      for (const variant of form.variants) {
        const rawOrig = String(variant.originalPrice ?? '').trim()
        if (rawOrig !== '' && Number(rawOrig) < Number(variant.price)) {
          setModalError(`Giá gốc của biến thể “${variant.name || variant.sku}” phải lớn hơn hoặc bằng giá bán.`)
          return
        }
      }
    }

    setSavingProduct(true)
    try {
      if (modalMode === 'create') {
        const created = await createAdminProduct({
          ...basePayload,
          variants: form.variants.map(buildVariantPayload),
        })
        toast.success(`Đã tạo sản phẩm “${created.name}”. Bạn có thể tải thêm ảnh gallery ngay.`)
        reloadProducts()
        if (modalOpenRef.current) {
          hydrateEditDetail(created)
          setModalMode('edit')
          setModalTab('images')
        }
      } else if (editingDetail) {
        const updated = await updateAdminProduct(editingDetail.id, {
          ...basePayload,
          thumbnailUrl: toStoredImagePath(editingDetail.thumbnailUrl || basePayload.thumbnailUrl, API_BASE_URL) || null,
        })
        if (modalOpenRef.current) {
          hydrateEditDetail(updated)
        }
        toast.success(`Đã cập nhật sản phẩm “${updated.name}”.`)
        reloadProducts()
      }
    } catch (error) {
      setModalError(extractAdminCatalogError(error, 'Không thể lưu thông tin sản phẩm.'))
    } finally {
      setSavingProduct(false)
    }
  }

  // ===================== BIẾN THỂ (EDIT MODE) =====================

  function openAddVariant() {
    setEditingVariantId(null)
    setVariantDraft(makeEmptyVariantDraft())
    setVariantError('')
    setVariantFormOpen(true)
  }

  function openEditVariant(variant) {
    setEditingVariantId(variant.id)
    setVariantDraft({
      localKey: `var-${variant.id}`,
      name: variant.name ?? '',
      sku: variant.sku ?? '',
      color: variant.color ?? '',
      storage: variant.storage ?? '',
      price: String(variant.price ?? ''),
      originalPrice: variant.originalPrice === null || variant.originalPrice === undefined ? '' : String(variant.originalPrice),
      stockQuantity: String(variant.stockQuantity ?? 0),
      imageUrl: toStoredImagePath(variant.imageUrl, API_BASE_URL),
      imagePreviewUrl: resolveAdminImagePreview(variant.imageUrl, API_BASE_URL),
      isActive: variant.isActive !== false,
    })
    setVariantError('')
    setConfirmDeleteVariantId(null)
    setVariantFormOpen(true)
  }

  async function handleUploadEditVariantImage(file) {
    setUploadingVariantImg(true)
    setVariantError('')
    try {
      const uploaded = await uploadSingleImage('variants', file)
      setVariantDraft((prev) => ({
        ...prev,
        imageUrl: uploaded.path || uploaded.url || '',
        imagePreviewUrl: uploaded.url || uploaded.path || '',
      }))
      toast.success('Đã tải ảnh biến thể.')
    } catch (error) {
      setVariantError(extractAdminCatalogError(error, 'Không thể tải ảnh biến thể.'))
    } finally {
      setUploadingVariantImg(false)
    }
  }

  async function handleSaveVariant(event) {
    event.preventDefault()
    if (!editingDetail) return
    setVariantError('')

    const rawOrig = String(variantDraft.originalPrice ?? '').trim()
    if (rawOrig !== '' && Number(rawOrig) < Number(variantDraft.price)) {
      setVariantError('Giá gốc phải lớn hơn hoặc bằng giá bán.')
      return
    }

    setSavingVariant(true)
    try {
      const payload = buildVariantPayload(variantDraft)
      if (editingVariantId === null) {
        await addAdminVariant(editingDetail.id, payload)
        toast.success(`Đã thêm biến thể “${payload.name}”.`)
      } else {
        await updateAdminVariant(editingDetail.id, editingVariantId, payload)
        toast.success(`Đã cập nhật biến thể “${payload.name}”.`)
      }
      setVariantFormOpen(false)
      setEditingVariantId(null)
      await refreshEditingDetailSafe(editingDetail.id, setVariantError)
    } catch (error) {
      setVariantError(extractAdminCatalogError(error, 'Không thể lưu biến thể.'))
    } finally {
      setSavingVariant(false)
    }
  }

  async function handleDeleteVariant(variant) {
    if (!editingDetail) return
    setVariantError('')
    setDeletingVariantId(variant.id)
    try {
      await deleteAdminVariant(editingDetail.id, variant.id)
      toast.info(`Đã xóa biến thể “${variant.name}”.`)
      setConfirmDeleteVariantId(null)
      await refreshEditingDetailSafe(editingDetail.id, setVariantError)
    } catch (error) {
      setVariantError(extractAdminCatalogError(error, 'Không thể xóa biến thể.'))
      setConfirmDeleteVariantId(null)
    } finally {
      setDeletingVariantId(null)
    }
  }

  // ===================== THƯ VIỆN ẢNH (EDIT MODE) =====================

  async function handleUploadGallery(event) {
    const files = Array.from(event.target.files || [])
    event.target.value = ''
    if (!files.length || !editingDetail) return
    const check = validateImageFiles(files, { maxFiles: 10, maxBytes: 5 * 1024 * 1024 })
    if (!check.ok) {
      setImageError(check.error)
      return
    }
    setImageError('')
    setUploadingGallery(true)
    try {
      await uploadProductImages(editingDetail.id, files)
      toast.success(`Đã tải lên ${files.length} ảnh.`)
      await refreshEditingDetailSafe(editingDetail.id, setImageError)
    } catch (error) {
      setImageError(extractAdminCatalogError(error, 'Không thể tải ảnh lên gallery.'))
    } finally {
      setUploadingGallery(false)
    }
  }

  async function handleSetThumbnail(image) {
    if (!editingDetail) return
    setImageError('')
    setBusyImageId(image.id)
    try {
      await setProductThumbnail(editingDetail.id, image.id)
      toast.success('Đã đặt làm ảnh đại diện.')
      await refreshEditingDetailSafe(editingDetail.id, setImageError)
    } catch (error) {
      setImageError(extractAdminCatalogError(error, 'Không thể đặt ảnh đại diện.'))
    } finally {
      setBusyImageId(null)
    }
  }

  async function handleDeleteImage(image) {
    if (!editingDetail) return
    setImageError('')
    setBusyImageId(image.id)
    try {
      await deleteProductImage(editingDetail.id, image.id)
      toast.info('Đã xóa ảnh khỏi thư viện.')
      setConfirmDeleteImageId(null)
      await refreshEditingDetailSafe(editingDetail.id, setImageError)
    } catch (error) {
      setImageError(extractAdminCatalogError(error, 'Không thể xóa ảnh.'))
      setConfirmDeleteImageId(null)
    } finally {
      setBusyImageId(null)
    }
  }

  return (
    <section className="admin-page adm-products-page">
      <div className="container">
        <div className="admin-breadcrumb">
          <span>Quản trị</span>
          <span>/</span>
          <strong>{catalogTabs[activeTab]}</strong>
        </div>

        <div className="admin-title-row">
          <div>
            <h1>Quản lý {catalogTabs[activeTab].toLocaleLowerCase('vi')}</h1>
            <p className="mb-0">Đồng bộ trực tiếp với API quản trị sản phẩm, danh mục, thương hiệu và thư viện ảnh.</p>
          </div>
          {activeTab === 'product' && (
            <button
              className="button-primary"
              disabled={!categories.length || !brands.length}
              onClick={openCreateModal}
              title={!categories.length || !brands.length ? 'Cần có ít nhất 1 danh mục và 1 thương hiệu trước' : undefined}
              type="button"
            >
              <Plus size={17} aria-hidden="true" /> Thêm sản phẩm
            </button>
          )}
        </div>

        {catalogState.error && (
          <p className="adm-form-alert mb-3" role="alert">
            {catalogState.error}
          </p>
        )}

        <nav aria-label="Quản trị danh mục sản phẩm" className="d-flex flex-wrap gap-2 mb-3">
          {Object.entries(catalogTabs).map(([key, label]) => (
            <button
              aria-pressed={activeTab === key}
              className={`btn btn-${activeTab === key ? 'primary' : 'outline-primary'}`}
              key={key}
              onClick={() => setActiveTab(key)}
              type="button"
            >
              {label}
            </button>
          ))}
        </nav>

        {activeTab !== 'product' ? (
          <AdminCatalogList
            error={catalogState.error}
            items={activeTab === 'category' ? categories : brands}
            key={activeTab}
            loading={catalogLoading}
            onReload={reloadCatalog}
            onSaved={() => {
              reloadCatalog()
              reloadProducts()
            }}
            type={activeTab}
          />
        ) : (
          <>
            <div className="admin-stats">
              <article>
                <span>Tổng sản phẩm</span>
                <strong>{totalCount}</strong>
                <small><Box size={14} /> Theo bộ lọc hiện tại</small>
              </article>
              <article>
                <span>Đang bán (trang này)</span>
                <strong>{activeOnPage}</strong>
                <small className="stat-positive">Trên {products.length} dòng hiển thị</small>
              </article>
              <article>
                <span>Tồn kho (trang này)</span>
                <strong>{stockOnPage.toLocaleString('vi-VN')}</strong>
                <small>Tổng số lượng biến thể</small>
              </article>
              <article>
                <span>Danh mục / Hãng</span>
                <strong>{categories.length} / {brands.length}</strong>
                <small>Dữ liệu trực tiếp từ API</small>
              </article>
            </div>

            {tableError && <p className="adm-form-alert mb-3" role="alert">{tableError}</p>}

            <div className="admin-table-card">
              <div className="table-toolbar">
                <div>
                  <h2>Danh sách sản phẩm</h2>
                  <span>{totalCount} sản phẩm</span>
                </div>
                <button className="button-secondary adm-inline-btn" disabled={productsLoading} onClick={reloadProducts} type="button">
                  <RefreshCw size={14} aria-hidden="true" /> Làm mới
                </button>
              </div>

              <form className="adm-product-filter-row" onSubmit={handleSearchSubmit}>
                <div className="adm-filter-search">
                  <Search size={16} aria-hidden="true" />
                  <input
                    aria-label="Tìm sản phẩm theo tên, slug hoặc SKU"
                    onChange={(event) => setSearchInput(event.target.value)}
                    placeholder="Tìm tên, slug, SKU…"
                    type="search"
                    value={searchInput}
                  />
                </div>
                <select
                  aria-label="Lọc theo danh mục"
                  onChange={(event) => setFilters((prev) => ({ ...prev, categoryId: event.target.value, page: 1 }))}
                  value={filters.categoryId}
                >
                  <option value="">Tất cả danh mục</option>
                  {categories.map((cat) => (
                    <option key={cat.id} value={cat.id}>{cat.name}</option>
                  ))}
                </select>
                <select
                  aria-label="Lọc theo thương hiệu"
                  onChange={(event) => setFilters((prev) => ({ ...prev, brandId: event.target.value, page: 1 }))}
                  value={filters.brandId}
                >
                  <option value="">Tất cả hãng</option>
                  {brands.map((brand) => (
                    <option key={brand.id} value={brand.id}>{brand.name}</option>
                  ))}
                </select>
                <select
                  aria-label="Lọc theo trạng thái"
                  onChange={(event) => setFilters((prev) => ({ ...prev, isActive: event.target.value, page: 1 }))}
                  value={filters.isActive}
                >
                  <option value="all">Tất cả trạng thái</option>
                  <option value="true">Đang bán</option>
                  <option value="false">Đang ẩn</option>
                </select>
                <button className="button-primary adm-inline-btn" type="submit">Lọc</button>
              </form>

              {productsError && (
                <div className="px-3 px-md-4 pb-3" role="alert">
                  <p className="adm-form-alert mb-0">{productsError}</p>
                </div>
              )}

              <div className="table-responsive">
                <table className="admin-table">
                  <thead>
                    <tr>
                      <th>SẢN PHẨM</th>
                      <th>BIẾN THỂ</th>
                      <th>GIÁ BÁN</th>
                      <th>TỒN KHO</th>
                      <th>TRẠNG THÁI</th>
                      <th>THAO TÁC</th>
                    </tr>
                  </thead>
                  <tbody>
                    {productsLoading && !products.length ? (
                      <tr>
                        <td className="empty-table" colSpan={6}>
                          <span role="status">Đang tải danh sách sản phẩm…</span>
                        </td>
                      </tr>
                    ) : !products.length ? (
                      <tr>
                        <td className="empty-table" colSpan={6}>
                          Không tìm thấy sản phẩm phù hợp.
                        </td>
                      </tr>
                    ) : (
                      products.map((product) => (
                        <tr key={product.id}>
                          <td>
                            <div className="table-product">
                              <img
                                alt=""
                                onError={(event) => { event.currentTarget.src = PRODUCT_FALLBACK_SVG }}
                                src={product.thumbnailUrl || PRODUCT_FALLBACK_SVG}
                              />
                              <div>
                                <strong>{product.name}</strong>
                                <span>{product.categoryName} · {product.brandName} · {product.slug}</span>
                              </div>
                            </div>
                          </td>
                          <td>{product.variantCount} biến thể</td>
                          <td><strong>{formatPriceRange(product.minPrice, product.maxPrice)}</strong></td>
                          <td>
                            {product.totalStock > 0
                              ? `${product.totalStock} sản phẩm`
                              : <span className="stock-empty">Hết hàng</span>}
                          </td>
                          <td>
                            <button
                              aria-label={product.isActive ? `Ẩn ${product.name}` : `Hiện ${product.name}`}
                              className={`status-pill adm-status-btn ${product.isActive ? 'status-live' : 'status-hidden'}`}
                              disabled={togglingId === product.id}
                              onClick={() => handleToggleProductStatus(product)}
                              title="Bấm để bật/tắt trạng thái hiển thị"
                              type="button"
                            >
                              <span />
                              {togglingId === product.id ? 'Đang lưu…' : product.isActive ? 'Đang bán' : 'Đang ẩn'}
                            </button>
                          </td>
                          <td>
                            {confirmDeleteId === product.id ? (
                              <div className="adm-inline-confirm">
                                <button
                                  className="adm-btn-danger-sm"
                                  disabled={deletingProductId === product.id}
                                  onClick={() => handleDeleteProduct(product)}
                                  type="button"
                                >
                                  {deletingProductId === product.id ? 'Đang xóa…' : 'Xác nhận'}
                                </button>
                                <button
                                  className="adm-btn-cancel-sm"
                                  disabled={deletingProductId === product.id}
                                  onClick={() => setConfirmDeleteId(null)}
                                  type="button"
                                >
                                  Hủy
                                </button>
                              </div>
                            ) : (
                              <div className="row-actions">
                                <button
                                  aria-label={`Sửa ${product.name}`}
                                  onClick={() => openEditModal(product.id, 'info')}
                                  title="Sửa sản phẩm"
                                  type="button"
                                >
                                  <Edit3 size={16} />
                                </button>
                                <button
                                  aria-label={`Xóa ${product.name}`}
                                  onClick={() => {
                                    setConfirmDeleteId(product.id)
                                    setTableError('')
                                  }}
                                  title="Xóa sản phẩm"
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

              <div className="table-footer">
                <span className="adm-pagination-info">
                  Trang {filters.page} / {totalPages} · {totalCount} sản phẩm
                </span>
                <div>
                  <button
                    disabled={filters.page <= 1 || productsLoading}
                    onClick={() => setFilters((prev) => ({ ...prev, page: Math.max(1, prev.page - 1) }))}
                    type="button"
                  >
                    Trước
                  </button>
                  <button className="page-number" type="button">{filters.page}</button>
                  <button
                    disabled={filters.page >= totalPages || productsLoading}
                    onClick={() => setFilters((prev) => ({ ...prev, page: Math.min(totalPages, prev.page + 1) }))}
                    type="button"
                  >
                    Sau
                  </button>
                </div>
              </div>
            </div>
          </>
        )}
      </div>

      {modalMode && (
        <div
          aria-labelledby="product-modal-heading"
          aria-modal="true"
          className="product-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) closeModal()
          }}
          role="dialog"
        >
          <div className="product-modal is-wide">
            <div className="modal-heading">
              <div>
                <span className="eyebrow">{modalMode === 'create' ? 'THÊM MỚI' : 'CẬP NHẬT'}</span>
                <h2 id="product-modal-heading">
                  {modalMode === 'create' ? 'Thêm sản phẩm mới' : `Sửa: ${editingDetail?.name || 'Đang tải…'}`}
                </h2>
              </div>
              <button aria-label="Đóng" className="modal-close" disabled={isModalBusy} onClick={closeModal} type="button">
                <X size={20} />
              </button>
            </div>

            {modalMode === 'edit' && editingDetail && (
              <div className="adm-modal-tabs" role="tablist">
                <button
                  aria-selected={modalTab === 'info'}
                  className={`adm-modal-tab ${modalTab === 'info' ? 'is-active' : ''}`}
                  onClick={() => setModalTab('info')}
                  role="tab"
                  type="button"
                >
                  Thông tin chung
                </button>
                <button
                  aria-selected={modalTab === 'variants'}
                  className={`adm-modal-tab ${modalTab === 'variants' ? 'is-active' : ''}`}
                  onClick={() => setModalTab('variants')}
                  role="tab"
                  type="button"
                >
                  Biến thể ({editingDetail.variants?.length ?? 0})
                </button>
                <button
                  aria-selected={modalTab === 'images'}
                  className={`adm-modal-tab ${modalTab === 'images' ? 'is-active' : ''}`}
                  onClick={() => setModalTab('images')}
                  role="tab"
                  type="button"
                >
                  Thư viện ảnh ({editingDetail.images?.length ?? 0})
                </button>
              </div>
            )}

            {modalLoading ? (
              <p role="status">Đang tải chi tiết sản phẩm…</p>
            ) : modalMode === 'edit' && !editingDetail && modalError ? (
              <div className="p-3" role="alert">
                <p className="adm-form-alert mb-3">{modalError}</p>
                {editingProductId && (
                  <button
                    className="button-secondary adm-inline-btn"
                    onClick={() => openEditModal(editingProductId, modalTab)}
                    type="button"
                  >
                    <RefreshCw size={14} aria-hidden="true" /> Thử tải lại
                  </button>
                )}
              </div>
            ) : modalMode === 'create' || modalTab === 'info' ? (
              <form onSubmit={handleSubmitProduct}>
                {modalError && <p className="adm-form-alert mb-3" role="alert">{modalError}</p>}

                <div className="modal-fields-row" style={{ marginTop: 0 }}>
                  <label className="form-field">
                    <span>Tên sản phẩm *</span>
                    <input
                      maxLength={200}
                      onChange={(event) => setForm((prev) => ({ ...prev, name: event.target.value }))}
                      placeholder="Ví dụ: iPhone 16 Pro Max"
                      required
                      value={form.name}
                    />
                  </label>
                  <label className="form-field">
                    <span>Slug (tùy chọn)</span>
                    <input
                      maxLength={220}
                      onChange={(event) => setForm((prev) => ({ ...prev, slug: event.target.value }))}
                      placeholder="Bỏ trống để tự tạo từ tên"
                      value={form.slug}
                    />
                  </label>
                </div>

                <div className="modal-fields-row">
                  <label className="form-field">
                    <span>Danh mục *</span>
                    <select
                      onChange={(event) => setForm((prev) => ({ ...prev, categoryId: event.target.value }))}
                      required
                      value={form.categoryId}
                    >
                      <option disabled value="">Chọn danh mục</option>
                      {categories.map((cat) => (
                        <option key={cat.id} value={cat.id}>{cat.name}</option>
                      ))}
                    </select>
                  </label>
                  <label className="form-field">
                    <span>Thương hiệu *</span>
                    <select
                      onChange={(event) => setForm((prev) => ({ ...prev, brandId: event.target.value }))}
                      required
                      value={form.brandId}
                    >
                      <option disabled value="">Chọn thương hiệu</option>
                      {brands.map((brand) => (
                        <option key={brand.id} value={brand.id}>{brand.name}</option>
                      ))}
                    </select>
                  </label>
                </div>

                <label className="form-field mt-3">
                  <span>Mô tả ngắn</span>
                  <input
                    maxLength={500}
                    onChange={(event) => setForm((prev) => ({ ...prev, shortDescription: event.target.value }))}
                    placeholder="Tóm tắt nổi bật hiển thị trên thẻ sản phẩm"
                    value={form.shortDescription}
                  />
                </label>

                <label className="form-field mt-3">
                  <span>Mô tả chi tiết</span>
                  <textarea
                    onChange={(event) => setForm((prev) => ({ ...prev, description: event.target.value }))}
                    placeholder="Nội dung chi tiết sản phẩm"
                    rows={3}
                    value={form.description}
                  />
                </label>

                <fieldset className="adm-catalog-form-section mt-3">
                  <legend className="fs-6 fw-semibold mb-1">Kích thước và trọng lượng (TrueScale 1:1)</legend>
                  <p className="adm-muted small mb-2">
                    Nhập đủ Rộng, Cao, Dày (mm, lớn hơn 0 và tối đa 1000). Với laptop, Cao là chiều sâu. Để trống mọi số đo nếu chưa có.
                  </p>
                  <div className="adm-catalog-form-grid">
                    {[
                      ['widthMm', 'Rộng (mm)', '1000', 'Ví dụ: 71.6'],
                      ['heightMm', 'Cao (mm)', '1000', 'Ví dụ: 147.6'],
                      ['thicknessMm', 'Dày (mm)', '1000', 'Ví dụ: 7.8'],
                      ['weightG', 'Trọng lượng (g)', '100000', 'Ví dụ: 170'],
                      ['screenInch', 'Màn hình (inch)', '100', 'Ví dụ: 6.1'],
                    ].map(([key, label, max, placeholder]) => (
                      <label className="form-field" key={key}>
                        <span>{label}</span>
                        <input
                          max={max}
                          min="0"
                          onChange={(event) => {
                            const input = event.currentTarget
                            const value = input.value
                            input.setCustomValidity(value !== '' && input.valueAsNumber === 0 ? 'Nhập số lớn hơn 0.' : '')
                            setForm((previous) => ({
                              ...previous,
                              dimensions: { ...(previous.dimensions || {}), [key]: value },
                            }))
                          }}
                          placeholder={placeholder}
                          step="any"
                          type="number"
                          value={form.dimensions?.[key] ?? ''}
                        />
                      </label>
                    ))}
                    <label className="form-field">
                      <span>Kiểu thiết bị (Form factor)</span>
                      <select
                        onChange={(event) =>
                          setForm((previous) => ({
                            ...previous,
                            dimensions: { ...(previous.dimensions || {}), formFactor: event.target.value },
                          }))
                        }
                        value={form.dimensions?.formFactor ?? ''}
                      >
                        <option value="">Chưa chọn</option>
                        <option value="phone">Điện thoại (phone)</option>
                        <option value="laptop">Laptop (laptop)</option>
                        <option value="tablet">Máy tính bảng (tablet)</option>
                        <option value="watch">Đồng hồ (watch)</option>
                        <option value="accessory">Phụ kiện (accessory)</option>
                      </select>
                    </label>
                  </div>
                </fieldset>

                <SpecsEditor
                  onChange={(specs) => setForm((prev) => ({ ...prev, specs }))}
                  rows={form.specs}
                />

                <label className="adm-check-field mt-3">
                  <input
                    checked={form.isActive}
                    onChange={(event) => setForm((prev) => ({ ...prev, isActive: event.target.checked }))}
                    type="checkbox"
                  />
                  <span>Hiển thị sản phẩm trên cửa hàng (Đang bán)</span>
                </label>

                {modalMode === 'create' && (
                  <div className="mt-4 d-grid gap-3">
                    <div className="adm-spec-editor-head">
                      <span>Biến thể khởi tạo ({form.variants.length})</span>
                      <button
                        className="button-secondary adm-inline-btn"
                        onClick={() =>
                          setForm((prev) => ({ ...prev, variants: [...prev.variants, makeEmptyVariantDraft()] }))
                        }
                        type="button"
                      >
                        <Plus size={14} aria-hidden="true" /> Thêm dòng biến thể
                      </button>
                    </div>
                    {form.variants.map((draft, index) => (
                      <div className="adm-variant-draft-card" key={draft.localKey}>
                        <div className="adm-variant-draft-head">
                          <strong>Biến thể #{index + 1}</strong>
                          {form.variants.length > 1 && (
                            <button
                              className="adm-btn-cancel-sm"
                              onClick={() =>
                                setForm((prev) => ({
                                  ...prev,
                                  variants: prev.variants.filter((item) => item.localKey !== draft.localKey),
                                }))
                              }
                              type="button"
                            >
                              Xóa dòng
                            </button>
                          )}
                        </div>
                        <VariantFields
                          draft={draft}
                          onChange={(field, value) => updateDraftVariant(draft.localKey, field, value)}
                          onUploadImage={(file) => handleUploadDraftVariantImage(draft.localKey, file)}
                          uploading={uploadingDraftKey === draft.localKey}
                        />
                      </div>
                    ))}
                  </div>
                )}

                <div className="modal-actions">
                  <button className="button-secondary" disabled={savingProduct} onClick={closeModal} type="button">
                    Đóng
                  </button>
                  <button className="button-primary" disabled={savingProduct || Boolean(uploadingDraftKey)} type="submit">
                    {savingProduct
                      ? 'Đang lưu…'
                      : modalMode === 'create'
                        ? 'Tạo sản phẩm'
                        : 'Lưu thông tin'}
                  </button>
                </div>
              </form>
            ) : modalTab === 'variants' && editingDetail ? (
              <div>
                <div className="adm-gallery-toolbar">
                  <span className="text-muted">Quản lý giá bán, tồn kho, SKU và trạng thái từng biến thể.</span>
                  <button className="button-primary adm-inline-btn" onClick={openAddVariant} type="button">
                    <Plus size={14} aria-hidden="true" /> Thêm biến thể
                  </button>
                </div>

                {variantError && <p className="adm-form-alert mb-3" role="alert">{variantError}</p>}

                {variantFormOpen && (
                  <form className="adm-variant-draft-card mb-3" onSubmit={handleSaveVariant}>
                    <div className="adm-variant-draft-head">
                      <strong>{editingVariantId === null ? 'Thêm biến thể mới' : 'Chỉnh sửa biến thể'}</strong>
                      <button
                        className="adm-btn-cancel-sm"
                        onClick={() => {
                          setVariantFormOpen(false)
                          setEditingVariantId(null)
                          setVariantError('')
                        }}
                        type="button"
                      >
                        Hủy
                      </button>
                    </div>
                    <VariantFields
                      draft={variantDraft}
                      onChange={(field, value) => setVariantDraft((prev) => ({ ...prev, [field]: value }))}
                      onUploadImage={handleUploadEditVariantImage}
                      uploading={uploadingVariantImg}
                    />
                    <div className="modal-actions" style={{ marginTop: 8 }}>
                      <button className="button-primary adm-inline-btn" disabled={savingVariant || uploadingVariantImg} type="submit">
                        {savingVariant ? 'Đang lưu…' : editingVariantId === null ? 'Lưu biến thể' : 'Cập nhật biến thể'}
                      </button>
                    </div>
                  </form>
                )}

                <div className="adm-variant-list">
                  {(editingDetail.variants || []).map((variant) => (
                    <div className="adm-variant-item" key={variant.id}>
                      <div className="adm-variant-item-main">
                        <img
                          alt=""
                          className="adm-variant-thumb"
                          onError={(event) => { event.currentTarget.src = PRODUCT_FALLBACK_SVG }}
                          src={variant.imageUrl || editingDetail.thumbnailUrl || PRODUCT_FALLBACK_SVG}
                        />
                        <div>
                          <div className="d-flex flex-wrap align-items-center gap-2">
                            <strong>{variant.name}</strong>
                            <span className="product-sku">{variant.sku}</span>
                            {variant.hasOrders && <span className="adm-variant-badge">Đã có đơn</span>}
                            {!variant.isActive && <span className="adm-variant-badge is-hidden">Đang ẩn</span>}
                          </div>
                          <div className="adm-variant-meta">
                            <span>Giá: <strong>{formatVnd(variant.price)}</strong></span>
                            {variant.originalPrice && <del>{formatVnd(variant.originalPrice)}</del>}
                            <span>Tồn: {variant.stockQuantity}</span>
                            {variant.color && <span>Màu: {variant.color}</span>}
                            {variant.storage && <span>Bộ nhớ: {variant.storage}</span>}
                          </div>
                        </div>
                      </div>

                      {confirmDeleteVariantId === variant.id ? (
                        <div className="adm-inline-confirm">
                          <button
                            className="adm-btn-danger-sm"
                            disabled={deletingVariantId === variant.id}
                            onClick={() => handleDeleteVariant(variant)}
                            type="button"
                          >
                            {deletingVariantId === variant.id ? 'Đang xóa…' : 'Xác nhận'}
                          </button>
                          <button
                            className="adm-btn-cancel-sm"
                            disabled={deletingVariantId === variant.id}
                            onClick={() => setConfirmDeleteVariantId(null)}
                            type="button"
                          >
                            Hủy
                          </button>
                        </div>
                      ) : (
                        <div className="row-actions">
                          <button
                            aria-label={`Sửa biến thể ${variant.name}`}
                            onClick={() => openEditVariant(variant)}
                            title="Sửa biến thể"
                            type="button"
                          >
                            <Edit3 size={16} />
                          </button>
                          <button
                            aria-label={`Xóa biến thể ${variant.name}`}
                            onClick={() => {
                              setConfirmDeleteVariantId(variant.id)
                              setVariantError('')
                            }}
                            title="Xóa biến thể"
                            type="button"
                          >
                            <Trash2 size={16} />
                          </button>
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            ) : modalTab === 'images' && editingDetail ? (
              <div>
                <div className="adm-gallery-toolbar">
                  <span className="text-muted">Hỗ trợ JPG/PNG/WEBP, mỗi ảnh tối đa 5 MB (tối đa 10 ảnh/lần).</span>
                  <label className={`button-primary adm-upload-btn ${uploadingGallery ? 'is-disabled' : ''}`}>
                    <Upload size={14} aria-hidden="true" />
                    <span>{uploadingGallery ? 'Đang tải…' : 'Tải thêm ảnh'}</span>
                    <input
                      accept="image/jpeg,image/png,image/webp"
                      disabled={uploadingGallery}
                      hidden
                      multiple
                      onChange={handleUploadGallery}
                      type="file"
                    />
                  </label>
                </div>

                {imageError && <p className="adm-form-alert mb-3" role="alert">{imageError}</p>}

                {!(editingDetail.images || []).length ? (
                  <p className="text-muted">Chưa có ảnh trong thư viện. Hãy tải ảnh lên để đặt ảnh đại diện.</p>
                ) : (
                  <div className="adm-gallery-grid">
                    {editingDetail.images.map((image) => {
                      const isThumb = sameImageReference(editingDetail.thumbnailUrl, image.url, API_BASE_URL)
                      return (
                        <div className={`adm-gallery-card ${isThumb ? 'is-thumbnail' : ''}`} key={image.id}>
                          <div className="adm-gallery-media">
                            <img
                              alt=""
                              onError={(event) => {
                                event.currentTarget.onerror = null
                                event.currentTarget.src = PRODUCT_FALLBACK_SVG
                              }}
                              src={image.url}
                            />
                            {isThumb && <span className="adm-thumb-badge">Ảnh đại diện</span>}
                          </div>
                          <div className="adm-gallery-actions">
                            {confirmDeleteImageId === image.id ? (
                              <>
                                <button
                                  className="adm-btn-danger-sm"
                                  disabled={busyImageId === image.id}
                                  onClick={() => handleDeleteImage(image)}
                                  type="button"
                                >
                                  Xác nhận xóa
                                </button>
                                <button
                                  className="adm-btn-cancel-sm"
                                  disabled={busyImageId === image.id}
                                  onClick={() => setConfirmDeleteImageId(null)}
                                  type="button"
                                >
                                  Hủy
                                </button>
                              </>
                            ) : (
                              <>
                                {!isThumb && (
                                  <button
                                    className="adm-btn-cancel-sm"
                                    disabled={busyImageId === image.id}
                                    onClick={() => handleSetThumbnail(image)}
                                    type="button"
                                  >
                                    <Star size={12} aria-hidden="true" /> Đặt làm đại diện
                                  </button>
                                )}
                                <button
                                  className="adm-btn-cancel-sm text-danger"
                                  disabled={busyImageId === image.id}
                                  onClick={() => {
                                    setConfirmDeleteImageId(image.id)
                                    setImageError('')
                                  }}
                                  type="button"
                                >
                                  <Trash2 size={12} aria-hidden="true" /> Xóa ảnh
                                </button>
                              </>
                            )}
                          </div>
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>
            ) : null}
          </div>
        </div>
      )}
    </section>
  )
}

export default AdminProductsPage
