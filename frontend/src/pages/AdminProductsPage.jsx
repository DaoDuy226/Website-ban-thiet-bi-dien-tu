import { useEffect, useMemo, useState } from 'react'
import {
  ArrowDownUp,
  Box,
  Edit3,
  Eye,
  EyeOff,
  Layers,
  Plus,
  RefreshCw,
  Search,
  Trash2,
  X,
} from 'lucide-react'
import { Link } from 'react-router-dom'
import { toast } from 'react-toastify'
import AdminCatalogList from '../components/AdminCatalogList'
import {
  deleteAdminProduct,
  loadAdminCatalog,
  saveAdminProduct,
  toggleAdminProductActive,
} from '../services/adminProductService'
import { formatVnd } from '../utils/formatters'

const catalogTabs = { product: 'Sản phẩm & Biến thể', category: 'Danh mục', brand: 'Hãng' }

function createEmptyVariant(index = 1) {
  return {
    id: 0,
    name: '',
    sku: `SKU-${Date.now().toString().slice(-4)}-${index}`,
    color: '',
    storage: '',
    price: '',
    originalPrice: '',
    stockQuantity: '10',
    isActive: true,
  }
}

function createEmptyForm(categories, brands) {
  return {
    name: '',
    slug: '',
    categoryId: String(categories[0]?.id ?? 1),
    brandId: String(brands[0]?.id ?? 1),
    shortDescription: '',
    thumbnailUrl: '',
    isActive: true,
    variants: [createEmptyVariant(1)],
  }
}

function AdminProductsPage() {
  const [products, setProducts] = useState([])
  const [categories, setCategories] = useState([])
  const [brands, setBrands] = useState([])
  const [source, setSource] = useState('local')
  const [sourceReason, setSourceReason] = useState(null)
  const [sourceWarning, setSourceWarning] = useState('')
  const [loading, setLoading] = useState(true)
  const [reloadTick, setReloadTick] = useState(0)

  const [activeTab, setActiveTab] = useState('product')
  const [search, setSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState('all')
  const [editingProductId, setEditingProductId] = useState(null)
  const [form, setForm] = useState(() => createEmptyForm([], []))
  const [modalOpen, setModalOpen] = useState(false)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    let cancelled = false
    loadAdminCatalog().then((res) => {
      if (cancelled) return
      setProducts(res.products)
      setCategories(res.categories)
      setBrands(res.brands)
      setSource(res.source)
      setSourceReason(res.reason)
      setSourceWarning(res.errorMessage || '')
      setLoading(false)
    })
    return () => {
      cancelled = true
    }
  }, [reloadTick])

  const visibleProducts = useMemo(() => {
    const q = search.trim().toLocaleLowerCase('vi')
    return products.filter((product) => {
      if (statusFilter === 'active' && !product.isActive) return false
      if (statusFilter === 'inactive' && product.isActive) return false
      if (!q) return true
      const variantText = (product.variants || []).map((v) => `${v.name} ${v.sku}`).join(' ')
      return `${product.name} ${product.slug} ${product.categoryName} ${product.brandName} ${variantText}`
        .toLocaleLowerCase('vi')
        .includes(q)
    })
  }, [products, search, statusFilter])

  const totalVariants = products.reduce((sum, p) => sum + (p.variants?.length || 0), 0)
  const totalStock = products.reduce((sum, p) => sum + (p.totalStock || 0), 0)
  const activeCount = products.filter((p) => p.isActive).length

  function openCreate() {
    setEditingProductId(null)
    setForm(createEmptyForm(categories, brands))
    setModalOpen(true)
  }

  function openEdit(product) {
    setEditingProductId(product.id)
    setForm({
      name: product.name || '',
      slug: product.slug || '',
      categoryId: String(product.categoryId || categories[0]?.id || 1),
      brandId: String(product.brandId || brands[0]?.id || 1),
      shortDescription: product.shortDescription || '',
      thumbnailUrl: product.thumbnailUrl || '',
      isActive: Boolean(product.isActive),
      variants:
        product.variants && product.variants.length > 0
          ? product.variants.map((v) => ({
              id: v.id || 0,
              name: v.name || '',
              sku: v.sku || '',
              color: v.color || '',
              storage: v.storage || '',
              price: String(v.price ?? ''),
              originalPrice: v.originalPrice ? String(v.originalPrice) : '',
              stockQuantity: String(v.stockQuantity ?? 0),
              isActive: v.isActive !== false,
            }))
          : [createEmptyVariant(1)],
    })
    setModalOpen(true)
  }

  function updateVariantField(index, field, value) {
    setForm((prev) => ({
      ...prev,
      variants: prev.variants.map((variant, idx) =>
        idx === index ? { ...variant, [field]: value } : variant,
      ),
    }))
  }

  function addVariantRow() {
    setForm((prev) => ({
      ...prev,
      variants: [...prev.variants, createEmptyVariant(prev.variants.length + 1)],
    }))
  }

  function removeVariantRow(index) {
    if (form.variants.length <= 1) {
      toast.warn('Mỗi sản phẩm cần ít nhất 1 biến thể.', { toastId: 'admin-min-variant' })
      return
    }
    setForm((prev) => ({
      ...prev,
      variants: prev.variants.filter((_, idx) => idx !== index),
    }))
  }

  async function handleSaveProduct(event) {
    event.preventDefault()
    if (!form.name.trim()) {
      toast.warn('Vui lòng nhập tên sản phẩm.')
      return
    }

    const parsedVariants = form.variants.map((v) => ({
      id: v.id > 0 ? v.id : null,
      name: v.name.trim(),
      sku: v.sku.trim(),
      color: v.color.trim() || null,
      storage: v.storage.trim() || null,
      price: Number(v.price),
      originalPrice: v.originalPrice === '' ? null : Number(v.originalPrice),
      stockQuantity: Number(v.stockQuantity),
      isActive: Boolean(v.isActive),
    }))

    for (const v of parsedVariants) {
      if (!v.name || !v.sku) {
        toast.warn('Mỗi biến thể phải có tên biến thể và mã SKU.')
        return
      }
      if (!Number.isFinite(v.price) || v.price < 0 || !Number.isFinite(v.stockQuantity) || v.stockQuantity < 0) {
        toast.warn(`Giá và tồn kho của biến thể "${v.name}" phải >= 0.`)
        return
      }
      if (v.originalPrice !== null && v.originalPrice < v.price) {
        toast.warn(`Giá gốc của "${v.name}" phải lớn hơn hoặc bằng giá bán.`)
        return
      }
    }

    setSaving(true)
    try {
      const payload = {
        name: form.name.trim(),
        slug: form.slug.trim() || null,
        categoryId: Number(form.categoryId),
        brandId: Number(form.brandId),
        shortDescription: form.shortDescription.trim() || null,
        description: form.shortDescription.trim() || null,
        thumbnailUrl: form.thumbnailUrl.trim() || null,
        isActive: Boolean(form.isActive),
        variants: parsedVariants,
      }

      const res = await saveAdminProduct({
        editingId: editingProductId,
        payload,
        source,
        categories,
        brands,
      })

      setProducts((prev) =>
        editingProductId
          ? prev.map((item) => (Number(item.id) === Number(editingProductId) ? res.product : item))
          : [res.product, ...prev],
      )
      setModalOpen(false)
      toast.success(
        editingProductId ? `Đã cập nhật "${res.product.name}".` : `Đã tạo sản phẩm "${res.product.name}".`,
      )
    } catch (error) {
      toast.error(error.message || 'Không thể lưu sản phẩm.')
    } finally {
      setSaving(false)
    }
  }

  async function handleToggleActive(product) {
    try {
      const res = await toggleAdminProductActive({ product, source })
      setProducts((prev) =>
        prev.map((item) => (Number(item.id) === Number(product.id) ? res.product : item)),
      )
      toast.info(
        res.product.isActive
          ? `Đã mở bán lại "${product.name}".`
          : `Đã ẩn sản phẩm "${product.name}" (IsActive = false).`,
      )
    } catch (error) {
      toast.error(error.message || 'Không thể đổi trạng thái sản phẩm.')
    }
  }

  async function handleDelete(product) {
    const confirmMsg = product.hasOrders
      ? `"${product.name}" đã có trong đơn hàng. Hệ thống sẽ ẩn sản phẩm (IsActive = false) thay vì xóa cứng. Tiếp tục?`
      : `Xóa vĩnh viễn "${product.name}" cùng toàn bộ biến thể?`
    if (!window.confirm(confirmMsg)) return

    try {
      const res = await deleteAdminProduct({ product, source })
      if (res.softHidden) {
        setProducts((prev) =>
          prev.map((item) =>
            Number(item.id) === Number(product.id)
              ? {
                  ...item,
                  isActive: false,
                  variants: item.variants.map((v) => ({ ...v, isActive: false })),
                }
              : item,
          ),
        )
        toast.info(res.message)
      } else {
        setProducts((prev) => prev.filter((item) => Number(item.id) !== Number(product.id)))
        toast.success(res.message)
      }
    } catch (error) {
      toast.error(error.message || 'Không thể xóa sản phẩm.')
    }
  }

  const categoryNames = categories.map((c) => c.name)
  const brandNames = brands.map((b) => b.name)
  const flatProductsForCatalogTab = products.map((p) => ({
    category: p.categoryName,
    brand: p.brandName,
  }))

  function updateCategoryList(oldName, newName) {
    if (oldName === null) {
      setCategories((prev) => [
        ...prev,
        { id: Math.max(10, ...prev.map((c) => c.id)) + 1, name: newName, slug: newName.toLowerCase() },
      ])
    } else if (newName === null) {
      setCategories((prev) => prev.filter((c) => c.name !== oldName))
    } else {
      setCategories((prev) => prev.map((c) => (c.name === oldName ? { ...c, name: newName } : c)))
      setProducts((prev) =>
        prev.map((p) => (p.categoryName === oldName ? { ...p, categoryName: newName } : p)),
      )
    }
  }

  function updateBrandList(oldName, newName) {
    if (oldName === null) {
      setBrands((prev) => [
        ...prev,
        { id: Math.max(10, ...prev.map((b) => b.id)) + 1, name: newName, slug: newName.toLowerCase() },
      ])
    } else if (newName === null) {
      setBrands((prev) => prev.filter((b) => b.name !== oldName))
    } else {
      setBrands((prev) => prev.map((b) => (b.name === oldName ? { ...b, name: newName } : b)))
      setProducts((prev) =>
        prev.map((p) => (p.brandName === oldName ? { ...p, brandName: newName } : p)),
      )
    }
  }

  return (
    <section className="container admin-page">
      <div className="admin-title-row">
        <div>
          <span className="eyebrow">QUẢN TRỊ DANH MỤC & SẢN PHẨM</span>
          <h1>Quản trị sản phẩm</h1>
          <p>
            Quản lý sản phẩm, biến thể (SKU, màu, dung lượng, giá, tồn kho) và trạng thái hiển thị
            IsActive.
          </p>
        </div>
        {activeTab === 'product' && (
          <button className="button-primary" onClick={openCreate} type="button">
            <Plus size={16} /> Thêm sản phẩm
          </button>
        )}
      </div>

      <div className="admin-stats">
        <article>
          <span>Tổng sản phẩm</span>
          <strong>{products.length}</strong>
          <small>
            {activeCount} đang bán · {products.length - activeCount} đang ẩn
          </small>
        </article>
        <article>
          <span>Tổng biến thể</span>
          <strong>{totalVariants}</strong>
          <small>Cấu hình màu / dung lượng</small>
        </article>
        <article>
          <span>Tổng tồn kho</span>
          <strong>{totalStock}</strong>
          <small>Cộng dồn toàn bộ SKU</small>
        </article>
        <article>
          <span>Nguồn dữ liệu</span>
          <strong>{source === 'api' ? 'Live API' : 'Cục bộ'}</strong>
          <small>{source === 'api' ? '/api/admin/products' : 'Lưu trên trình duyệt'}</small>
        </article>
      </div>

      <div className={`admin-notice ${source === 'api' ? 'is-live' : ''}`}>
        <Box size={16} />
        <span>
          {source === 'api'
            ? 'Đang kết nối trực tiếp Back-end API /api/admin/products (vai trò Admin).'
            : sourceWarning ||
              (sourceReason === 'unauthenticated'
                ? 'Chưa đăng nhập tài khoản Admin — thay đổi đang lưu cục bộ. Đăng nhập Admin để đồng bộ SQL Server.'
                : 'Chưa kết nối được API /api/admin/products — đang vận hành với kho lưu cục bộ.')}
        </span>
        {source !== 'api' && (
          <div className="admin-notice-actions">
            {sourceReason === 'unauthenticated' && (
              <Link className="button-text" to="/login">
                Đăng nhập Admin
              </Link>
            )}
            <button
              className="button-text"
              onClick={() => setReloadTick((prev) => prev + 1)}
              type="button"
            >
              <RefreshCw size={14} /> Kết nối lại
            </button>
          </div>
        )}
      </div>

      <div className="category-filters my-3" role="tablist" aria-label="Mục quản trị">
        {Object.entries(catalogTabs).map(([key, label]) => (
          <button
            aria-selected={activeTab === key}
            className={activeTab === key ? 'filter-chip active' : 'filter-chip'}
            key={key}
            onClick={() => setActiveTab(key)}
            role="tab"
            type="button"
          >
            {label}
          </button>
        ))}
      </div>

      {activeTab === 'product' ? (
        <div className="admin-table-card">
          <div className="table-toolbar">
            <div className="table-tools">
              <label className="admin-search">
                <Search size={15} />
                <input
                  aria-label="Tìm sản phẩm hoặc SKU"
                  onChange={(event) => setSearch(event.target.value)}
                  placeholder="Tìm tên sản phẩm, SKU, danh mục, hãng…"
                  value={search}
                />
              </label>
              <select
                aria-label="Lọc trạng thái bán"
                className="admin-status-select"
                onChange={(event) => setStatusFilter(event.target.value)}
                value={statusFilter}
              >
                <option value="all">Tất cả trạng thái</option>
                <option value="active">Đang bán (IsActive)</option>
                <option value="inactive">Đang ẩn</option>
              </select>
            </div>
            <span className="table-count">
              <ArrowDownUp size={13} /> Hiển thị {visibleProducts.length}/{products.length} sản phẩm
            </span>
          </div>

          <div className="table-scroll">
            <table className="admin-table">
              <thead>
                <tr>
                  <th>Sản phẩm</th>
                  <th>Danh mục / Hãng</th>
                  <th>Biến thể & SKU</th>
                  <th>Khoảng giá</th>
                  <th>Tồn kho</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td className="empty-table" colSpan="7">
                      Đang tải danh sách sản phẩm…
                    </td>
                  </tr>
                ) : visibleProducts.length > 0 ? (
                  visibleProducts.map((product) => (
                    <tr key={product.id}>
                      <td>
                        <div className="product-cell">
                          {product.thumbnailUrl ? (
                            <img alt={product.name} src={product.thumbnailUrl} />
                          ) : (
                            <span className="admin-thumb-fallback">
                              <Box size={16} />
                            </span>
                          )}
                          <div>
                            <strong>{product.name}</strong>
                            <small className="admin-slug-sub">/{product.slug}</small>
                          </div>
                        </div>
                      </td>
                      <td>
                        <div>{product.categoryName}</div>
                        <small className="admin-slug-sub">{product.brandName}</small>
                      </td>
                      <td>
                        <div className="admin-variants-summary">
                          <span className="admin-variant-count-pill">
                            <Layers size={12} /> {product.variants?.length || 0} biến thể
                          </span>
                          <small className="admin-slug-sub">
                            {(product.variants || [])
                              .slice(0, 2)
                              .map((v) => v.sku)
                              .join(', ')}
                            {(product.variants?.length || 0) > 2 ? '…' : ''}
                          </small>
                        </div>
                      </td>
                      <td>
                        <strong>{formatVnd(product.minPrice)}</strong>
                        {product.maxPrice > product.minPrice && (
                          <small className="admin-slug-sub">→ {formatVnd(product.maxPrice)}</small>
                        )}
                      </td>
                      <td>{product.totalStock}</td>
                      <td>
                        <span
                          className={`status-pill ${product.isActive ? '' : 'is-inactive'}`}
                        >
                          {product.isActive ? 'Đang bán' : 'Đang ẩn'}
                        </span>
                      </td>
                      <td className="row-actions">
                        <button
                          aria-label={product.isActive ? `Ẩn ${product.name}` : `Mở bán ${product.name}`}
                          onClick={() => handleToggleActive(product)}
                          title={product.isActive ? 'Ẩn sản phẩm (IsActive = false)' : 'Mở bán lại'}
                          type="button"
                        >
                          {product.isActive ? <EyeOff size={15} /> : <Eye size={15} />}
                        </button>
                        <button
                          aria-label={`Sửa ${product.name}`}
                          onClick={() => openEdit(product)}
                          title="Sửa sản phẩm & biến thể"
                          type="button"
                        >
                          <Edit3 size={15} />
                        </button>
                        <button
                          aria-label={`Xóa ${product.name}`}
                          onClick={() => handleDelete(product)}
                          title={product.hasOrders ? 'Ẩn mềm (đã có đơn hàng)' : 'Xóa sản phẩm'}
                          type="button"
                        >
                          <Trash2 size={15} />
                        </button>
                      </td>
                    </tr>
                  ))
                ) : (
                  <tr>
                    <td className="empty-table" colSpan="7">
                      Không tìm thấy sản phẩm phù hợp.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      ) : activeTab === 'category' ? (
        <AdminCatalogList
          field="category"
          label="Danh mục"
          names={categoryNames}
          onChange={updateCategoryList}
          products={flatProductsForCatalogTab}
        />
      ) : (
        <AdminCatalogList
          field="brand"
          label="Hãng"
          names={brandNames}
          onChange={updateBrandList}
          products={flatProductsForCatalogTab}
        />
      )}

      {modalOpen && (
        <div
          className="modal-backdrop admin-product-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setModalOpen(false)
          }}
          role="dialog"
          aria-modal="true"
        >
          <div className="product-modal admin-product-modal-wide">
            <div className="modal-heading">
              <div>
                <span className="eyebrow">QUẢN LÝ SẢN PHẨM & BIẾN THỂ</span>
                <h2>{editingProductId ? 'Chỉnh sửa sản phẩm' : 'Thêm sản phẩm mới'}</h2>
              </div>
              <button
                aria-label="Đóng"
                className="modal-close"
                onClick={() => setModalOpen(false)}
                type="button"
              >
                <X size={18} />
              </button>
            </div>

            <form className="admin-product-form" onSubmit={handleSaveProduct}>
              <div className="modal-fields-row">
                <label className="form-field">
                  <span>Tên sản phẩm *</span>
                  <input
                    onChange={(event) => setForm({ ...form, name: event.target.value })}
                    placeholder="Ví dụ: iPhone 16 Pro Max"
                    required
                    value={form.name}
                  />
                </label>
                <label className="form-field">
                  <span>Slug URL (để trống tự tạo)</span>
                  <input
                    onChange={(event) => setForm({ ...form, slug: event.target.value })}
                    placeholder="apple-iphone-16-pro-max"
                    value={form.slug}
                  />
                </label>
              </div>

              <div className="modal-fields-row">
                <label className="form-field">
                  <span>Danh mục *</span>
                  <select
                    onChange={(event) => setForm({ ...form, categoryId: event.target.value })}
                    value={form.categoryId}
                  >
                    {categories.map((cat) => (
                      <option key={cat.id} value={cat.id}>
                        {cat.name}
                      </option>
                    ))}
                  </select>
                </label>
                <label className="form-field">
                  <span>Thương hiệu *</span>
                  <select
                    onChange={(event) => setForm({ ...form, brandId: event.target.value })}
                    value={form.brandId}
                  >
                    {brands.map((brand) => (
                      <option key={brand.id} value={brand.id}>
                        {brand.name}
                      </option>
                    ))}
                  </select>
                </label>
              </div>

              <div className="modal-fields-row">
                <label className="form-field">
                  <span>Ảnh đại diện (URL)</span>
                  <input
                    onChange={(event) => setForm({ ...form, thumbnailUrl: event.target.value })}
                    placeholder="https://... hoặc /uploads/products/..."
                    value={form.thumbnailUrl}
                  />
                </label>
                <label className="form-field admin-checkbox-field">
                  <span>Trạng thái kinh doanh</span>
                  <div className="admin-checkbox-wrap">
                    <input
                      checked={form.isActive}
                      onChange={(event) => setForm({ ...form, isActive: event.target.checked })}
                      type="checkbox"
                    />
                    <span>Hiển thị bán trên cửa hàng (IsActive)</span>
                  </div>
                </label>
              </div>

              <label className="form-field">
                <span>Mô tả ngắn</span>
                <input
                  onChange={(event) => setForm({ ...form, shortDescription: event.target.value })}
                  placeholder="Tóm tắt cấu hình nổi bật của sản phẩm"
                  value={form.shortDescription}
                />
              </label>

              <div className="admin-variants-editor">
                <div className="admin-variants-editor-head">
                  <h3>Danh sách biến thể ({form.variants.length})</h3>
                  <button className="button-secondary" onClick={addVariantRow} type="button">
                    <Plus size={14} /> Thêm biến thể
                  </button>
                </div>

                <div className="admin-variants-list">
                  {form.variants.map((variant, index) => (
                    <div className="admin-variant-card" key={`${variant.id}-${index}`}>
                      <div className="admin-variant-card-head">
                        <strong>Biến thể #{index + 1}</strong>
                        <div className="admin-variant-card-tools">
                          <label className="admin-inline-check">
                            <input
                              checked={variant.isActive}
                              onChange={(event) =>
                                updateVariantField(index, 'isActive', event.target.checked)
                              }
                              type="checkbox"
                            />
                            <span>Đang bán</span>
                          </label>
                          <button
                            aria-label={`Xóa biến thể ${index + 1}`}
                            className="admin-variant-remove"
                            onClick={() => removeVariantRow(index)}
                            type="button"
                          >
                            <Trash2 size={14} />
                          </button>
                        </div>
                      </div>

                      <div className="admin-variant-grid">
                        <label className="form-field">
                          <span>Tên biến thể *</span>
                          <input
                            onChange={(event) =>
                              updateVariantField(index, 'name', event.target.value)
                            }
                            placeholder="Titan Đen · 256 GB"
                            required
                            value={variant.name}
                          />
                        </label>
                        <label className="form-field">
                          <span>Mã SKU *</span>
                          <input
                            onChange={(event) =>
                              updateVariantField(index, 'sku', event.target.value)
                            }
                            placeholder="APL-16PM-256-BK"
                            required
                            value={variant.sku}
                          />
                        </label>
                        <label className="form-field">
                          <span>Màu sắc</span>
                          <input
                            onChange={(event) =>
                              updateVariantField(index, 'color', event.target.value)
                            }
                            placeholder="Titan Đen"
                            value={variant.color}
                          />
                        </label>
                        <label className="form-field">
                          <span>Dung lượng</span>
                          <input
                            onChange={(event) =>
                              updateVariantField(index, 'storage', event.target.value)
                            }
                            placeholder="256 GB"
                            value={variant.storage}
                          />
                        </label>
                        <label className="form-field">
                          <span>Giá bán (VND) *</span>
                          <input
                            min="0"
                            onChange={(event) =>
                              updateVariantField(index, 'price', event.target.value)
                            }
                            required
                            type="number"
                            value={variant.price}
                          />
                        </label>
                        <label className="form-field">
                          <span>Giá gốc (VND)</span>
                          <input
                            min="0"
                            onChange={(event) =>
                              updateVariantField(index, 'originalPrice', event.target.value)
                            }
                            type="number"
                            value={variant.originalPrice}
                          />
                        </label>
                        <label className="form-field">
                          <span>Tồn kho *</span>
                          <input
                            min="0"
                            onChange={(event) =>
                              updateVariantField(index, 'stockQuantity', event.target.value)
                            }
                            required
                            type="number"
                            value={variant.stockQuantity}
                          />
                        </label>
                      </div>
                    </div>
                  ))}
                </div>
              </div>

              <div className="modal-actions">
                <button
                  className="button-secondary"
                  onClick={() => setModalOpen(false)}
                  type="button"
                >
                  Hủy
                </button>
                <button className="button-primary" disabled={saving} type="submit">
                  {saving ? 'Đang lưu…' : editingProductId ? 'Lưu thay đổi' : 'Tạo sản phẩm'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </section>
  )
}

export default AdminProductsPage
