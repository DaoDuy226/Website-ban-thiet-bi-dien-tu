import { useEffect, useMemo, useState } from 'react'
import {
  CalendarClock,
  Check,
  ChevronLeft,
  ChevronRight,
  Clock,
  Pencil,
  Plus,
  RefreshCw,
  Search,
  Trash2,
  X,
  Zap,
} from 'lucide-react'
import { AdminBadge, AdminPageHeading, AdminProductThumb } from '../components/AdminOrdersLayout'
import {
  createFlashSaleCampaign,
  deleteFlashSaleCampaign,
  deleteFlashSaleItem,
  fetchAdminFlashSaleDetail,
  fetchAdminFlashSales,
  fetchCatalogProductsForPicker,
  setFlashSaleActive,
  updateFlashSaleCampaign,
  updateFlashSaleItem,
  upsertFlashSaleItem,
} from '../services/flashSaleService'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import { scheduleInstant, toVietnamMinute } from '../utils/vietnamDateTime'
import {
  extractApiError,
  formatCountdown,
  formatFlashSaleTime,
  getCampaignStatus,
  validateFlashSaleCampaign,
  validateFlashSaleItem,
} from '../utils/flashSale'
import '../styles/flashSale.css'

const LIST_PAGE_SIZE = 20

function buildDefaultCampaignForm() {
  const hour = 60 * 60 * 1000
  const start = (Math.floor(Date.now() / hour) + 1) * hour
  const startsAtLocal = toVietnamMinute(start)
  const endsAtLocal = toVietnamMinute(start + 12 * hour)
  return {
    name: '',
    startsAt: startsAtLocal,
    endsAt: endsAtLocal,
    isActive: true,
    initialStartsAtLocal: startsAtLocal,
    initialEndsAtLocal: endsAtLocal,
    originalStartsAt: null,
    originalEndsAt: null,
  }
}

export default function AdminFlashSalesPage() {
  const [statusFilter, setStatusFilter] = useState('all')
  const [listPage, setListPage] = useState(1)
  const [search, setSearch] = useState('')
  const [listReloadKey, setListReloadKey] = useState(0)
  const [listState, setListState] = useState(null)

  const [selectedCampaignId, setSelectedCampaignId] = useState(null)
  const [detailReloadKey, setDetailReloadKey] = useState(0)
  const [detailState, setDetailState] = useState(null)

  const [products, setProducts] = useState([])
  const [pickerReload, setPickerReload] = useState(0)
  const [productsError, setProductsError] = useState('')
  const [productSearch, setProductSearch] = useState('')
  const [nowMs, setNowMs] = useState(() => Date.now())

  const [campaignFormOpen, setCampaignFormOpen] = useState(false)
  const [editingCampaignId, setEditingCampaignId] = useState(null)
  const [campaignForm, setCampaignForm] = useState(() => buildDefaultCampaignForm())
  const [campaignError, setCampaignError] = useState('')
  const [savingCampaign, setSavingCampaign] = useState(false)
  const [feedback, setFeedback] = useState(null)
  const [confirmDeleteCampaignId, setConfirmDeleteCampaignId] = useState(null)
  const [busyAction, setBusyAction] = useState(false)

  const [itemProductId, setItemProductId] = useState('')
  const [itemVariantId, setItemVariantId] = useState('')
  const [itemSalePrice, setItemSalePrice] = useState('')
  const [itemQuantity, setItemQuantity] = useState('10')
  const [itemError, setItemError] = useState('')
  const [savingItem, setSavingItem] = useState(false)

  const [editingItemId, setEditingItemId] = useState(null)
  const [editItemPrice, setEditItemPrice] = useState('')
  const [editItemQuantity, setEditItemQuantity] = useState('')
  const [confirmDeleteItemId, setConfirmDeleteItemId] = useState(null)

  useEffect(() => {
    const controller = new AbortController()
    fetchCatalogProductsForPicker(controller.signal)
      .then((list) => {
        if (controller.signal.aborted) return
        setProducts(list)
        setProductsError('')
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setProductsError(extractApiError(error, 'Không tải được danh sách sản phẩm/biến thể từ API.'))
        }
      })
    return () => controller.abort()
  }, [pickerReload])

  useEffect(() => {
    const controller = new AbortController()
    fetchAdminFlashSales({ status: statusFilter, page: listPage, pageSize: LIST_PAGE_SIZE }, controller.signal)
      .then((res) => {
        if (!controller.signal.aborted) {
          setListState({
            ...res,
            failed: false,
            errorMessage: '',
            requestKey: `${statusFilter}-${listPage}-${listReloadKey}`,
          })
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setListState({
            page: listPage,
            pageSize: LIST_PAGE_SIZE,
            totalCount: 0,
            totalPages: 1,
            items: [],
            failed: true,
            errorMessage: extractApiError(error, 'Không tải được danh sách Flash Sale.'),
            requestKey: `${statusFilter}-${listPage}-${listReloadKey}`,
          })
        }
      })
    return () => controller.abort()
  }, [statusFilter, listPage, listReloadKey])

  useEffect(() => {
    const timer = window.setInterval(() => setNowMs(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])

  const listRequestKey = `${statusFilter}-${listPage}-${listReloadKey}`
  const listLoading = !listState || listState.requestKey !== listRequestKey
  const campaigns = useMemo(() => listState?.items ?? [], [listState])

  const filteredCampaigns = useMemo(() => {
    const q = search.trim().toLocaleLowerCase('vi')
    if (!q) return campaigns
    return campaigns.filter((campaign) => campaign.name.toLocaleLowerCase('vi').includes(q))
  }, [campaigns, search])

  const activeCampaignId = useMemo(() => {
    if (selectedCampaignId !== null && campaigns.some((c) => c.id === selectedCampaignId)) {
      return selectedCampaignId
    }
    return filteredCampaigns[0]?.id ?? null
  }, [campaigns, filteredCampaigns, selectedCampaignId])

  useEffect(() => {
    if (!activeCampaignId) return
    const controller = new AbortController()
    fetchAdminFlashSaleDetail(activeCampaignId, controller.signal)
      .then((detail) => {
        if (!controller.signal.aborted) {
          setDetailState({
            id: activeCampaignId,
            reloadKey: detailReloadKey,
            detail,
            failed: false,
            errorMessage: '',
          })
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setDetailState({
            id: activeCampaignId,
            reloadKey: detailReloadKey,
            detail: null,
            failed: true,
            errorMessage: extractApiError(error, 'Không tải được chi tiết đợt Flash Sale.'),
          })
        }
      })
    return () => controller.abort()
  }, [activeCampaignId, detailReloadKey])

  const detailLoading = Boolean(
    activeCampaignId &&
      (!detailState || detailState.id !== activeCampaignId || detailState.reloadKey !== detailReloadKey),
  )
  const selectedDetail =
    activeCampaignId && detailState?.id === activeCampaignId && !detailState.failed
      ? detailState.detail
      : null

  const stats = useMemo(() => {
    let running = 0
    let upcoming = 0
    let other = 0
    for (const campaign of campaigns) {
      const status = getCampaignStatus(campaign, nowMs).key
      if (status === 'running') running += 1
      else if (status === 'upcoming') upcoming += 1
      else other += 1
    }
    return {
      total: campaigns.length,
      running,
      upcoming,
      other,
    }
  }, [campaigns, nowMs])

  const filteredProducts = useMemo(() => {
    const q = productSearch.trim().toLocaleLowerCase('vi')
    if (!q) return products
    return products.filter((product) => {
      if (product.name.toLocaleLowerCase('vi').includes(q)) return true
      return (product.variants ?? []).some(
        (v) =>
          String(v.sku ?? '').toLocaleLowerCase('vi').includes(q) ||
          String(v.name ?? '').toLocaleLowerCase('vi').includes(q),
      )
    })
  }, [products, productSearch])

  const selectedProduct = useMemo(
    () => products.find((p) => String(p.id) === String(itemProductId)) ?? null,
    [products, itemProductId],
  )
  const variantOptions = useMemo(() => selectedProduct?.variants ?? [], [selectedProduct])
  const selectedVariant = useMemo(
    () => variantOptions.find((v) => String(v.id) === String(itemVariantId)) ?? null,
    [variantOptions, itemVariantId],
  )

  const existingVariantIds = useMemo(
    () => new Set((selectedDetail?.items ?? []).map((item) => item.variantId)),
    [selectedDetail],
  )

  const previewDiscount = selectedVariant
    ? calcDiscountPercent(Number(itemSalePrice), selectedVariant.price)
    : null
  const qtyExceedsStock = Boolean(
    selectedVariant &&
      Number.isInteger(Number(itemQuantity)) &&
      Number(itemQuantity) > selectedVariant.stockQuantity,
  )

  function showNotice(type, text) {
    setFeedback({ type, text })
  }

  function applyUpdatedDetail(detail) {
    setDetailState({
      id: detail.id,
      reloadKey: detailReloadKey,
      detail,
      failed: false,
      errorMessage: '',
    })
    setListReloadKey((k) => k + 1)
  }

  function openCreateCampaign() {
    setEditingCampaignId(null)
    setCampaignForm(buildDefaultCampaignForm())
    setCampaignError('')
    setCampaignFormOpen(true)
  }

  function openEditCampaign(campaign) {
    const startsAtLocal = toVietnamMinute(campaign.startsAt)
    const endsAtLocal = toVietnamMinute(campaign.endsAt)
    setEditingCampaignId(campaign.id)
    setCampaignForm({
      name: campaign.name,
      startsAt: startsAtLocal,
      endsAt: endsAtLocal,
      isActive: campaign.isActive,
      initialStartsAtLocal: startsAtLocal,
      initialEndsAtLocal: endsAtLocal,
      originalStartsAt: campaign.startsAt,
      originalEndsAt: campaign.endsAt,
    })
    setCampaignError('')
    setCampaignFormOpen(true)
  }

  async function handleSaveCampaign(event) {
    event.preventDefault()
    if (savingCampaign) return
    setCampaignError('')
    setFeedback(null)

    const isEditing = editingCampaignId !== null
    const timeChanged =
      !isEditing ||
      campaignForm.startsAt !== campaignForm.initialStartsAtLocal ||
      campaignForm.endsAt !== campaignForm.initialEndsAtLocal

    const isoPayload = {
      name: campaignForm.name.trim(),
      startsAt: scheduleInstant(campaignForm.startsAt, campaignForm.originalStartsAt),
      endsAt: scheduleInstant(campaignForm.endsAt, campaignForm.originalEndsAt),
      isActive: Boolean(campaignForm.isActive),
    }

    const validationMsg = validateFlashSaleCampaign(isoPayload, { requireFutureEnd: timeChanged })
    if (validationMsg) {
      setCampaignError(validationMsg)
      return
    }

    setSavingCampaign(true)
    try {
      if (!isEditing) {
        const created = await createFlashSaleCampaign(isoPayload)
        setSelectedCampaignId(created.id)
        setDetailState({
          id: created.id,
          reloadKey: detailReloadKey,
          detail: created,
          failed: false,
          errorMessage: '',
        })
        setListPage(1)
        setListReloadKey((k) => k + 1)
        showNotice('success', `Đã tạo đợt Flash Sale “${created.name}”.`)
      } else {
        const updated = await updateFlashSaleCampaign(editingCampaignId, isoPayload)
        applyUpdatedDetail(updated)
        showNotice('success', `Đã cập nhật đợt “${updated.name}”.`)
      }
      setCampaignFormOpen(false)
      setEditingCampaignId(null)
    } catch (error) {
      setCampaignError(extractApiError(error, 'Không thể lưu đợt Flash Sale.'))
    } finally {
      setSavingCampaign(false)
    }
  }

  async function handleToggleCampaignActive(campaign) {
    if (busyAction) return
    setFeedback(null)
    setBusyAction(true)
    try {
      const updated = await setFlashSaleActive(campaign.id, !campaign.isActive)
      if (activeCampaignId === updated.id) {
        applyUpdatedDetail(updated)
      } else {
        setListReloadKey((k) => k + 1)
      }
      showNotice(
        'success',
        updated.isActive ? `Đã bật đợt “${updated.name}”.` : `Đã tạm tắt đợt “${updated.name}”.`,
      )
    } catch (error) {
      showNotice('error', extractApiError(error, 'Không thể đổi trạng thái đợt Flash Sale.'))
    } finally {
      setBusyAction(false)
    }
  }

  async function handleDeleteCampaign(campaign) {
    if (busyAction) return
    setFeedback(null)
    setBusyAction(true)
    try {
      await deleteFlashSaleCampaign(campaign.id)
      if (selectedCampaignId === campaign.id) {
        setSelectedCampaignId(null)
        setDetailState(null)
      }
      setConfirmDeleteCampaignId(null)
      if (campaigns.length === 1 && listPage > 1) {
        setListPage((p) => p - 1)
      }
      setListReloadKey((k) => k + 1)
      showNotice('success', `Đã xóa đợt “${campaign.name}”.`)
    } catch (error) {
      showNotice('error', extractApiError(error, 'Không thể xóa đợt Flash Sale.'))
    } finally {
      setBusyAction(false)
    }
  }

  function handleSelectProduct(nextProductId) {
    setItemProductId(nextProductId)
    setItemError('')
    const product = products.find((p) => String(p.id) === String(nextProductId))
    const firstVariant =
      product?.variants?.find((v) => !existingVariantIds.has(v.id)) ?? product?.variants?.[0]
    setItemVariantId(firstVariant ? String(firstVariant.id) : '')
    if (firstVariant?.price) {
      setItemSalePrice(String(Math.max(1000, Math.round((firstVariant.price * 0.9) / 10000) * 10000)))
    } else {
      setItemSalePrice('')
    }
  }

  function handleSelectVariant(nextVariantId) {
    setItemVariantId(nextVariantId)
    setItemError('')
    const variant = variantOptions.find((v) => String(v.id) === String(nextVariantId))
    if (variant?.price) {
      setItemSalePrice(String(Math.max(1000, Math.round((variant.price * 0.9) / 10000) * 10000)))
    }
  }

  async function handleAddItem(event) {
    event.preventDefault()
    if (!selectedDetail || savingItem) return
    setItemError('')
    setFeedback(null)

    const payload = {
      variantId: Number(itemVariantId),
      salePrice: Number(itemSalePrice),
      quantity: Number(itemQuantity),
    }
    const validationMsg = validateFlashSaleItem(
      payload,
      selectedVariant?.price,
      selectedDetail.items,
      null,
    )
    if (validationMsg) {
      setItemError(validationMsg)
      return
    }

    setSavingItem(true)
    try {
      const updated = await upsertFlashSaleItem(selectedDetail.id, payload)
      applyUpdatedDetail(updated)
      setItemProductId('')
      setItemVariantId('')
      setItemSalePrice('')
      setItemQuantity('10')
      showNotice(
        'success',
        `Đã thêm biến thể “${selectedVariant?.name || selectedVariant?.sku || payload.variantId}” vào đợt sale.`,
      )
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể thêm biến thể vào Flash Sale.'))
      if ([400, 409].includes(error.response?.status)) {
        setDetailReloadKey((value) => value + 1)
        setListReloadKey((value) => value + 1)
      }
    } finally {
      setSavingItem(false)
    }
  }

  function startEditItem(item) {
    setEditingItemId(item.id)
    setEditItemPrice(String(item.salePrice))
    setEditItemQuantity(String(item.quantity))
    setItemError('')
    setConfirmDeleteItemId(null)
  }

  async function handleSaveEditItem(item) {
    if (!selectedDetail || busyAction) return
    setItemError('')
    setFeedback(null)

    const payload = {
      variantId: item.variantId,
      salePrice: Number(editItemPrice),
      quantity: Number(editItemQuantity),
    }
    const validationMsg = validateFlashSaleItem(
      payload,
      item.originalPrice,
      selectedDetail.items,
      item.id,
    )
    if (validationMsg) {
      setItemError(validationMsg)
      return
    }
    if (Number(editItemQuantity) < item.soldCount) {
      setItemError(`Số suất không được nhỏ hơn số đã bán (${item.soldCount}).`)
      return
    }

    setBusyAction(true)
    try {
      const updated = await updateFlashSaleItem(selectedDetail.id, item.id, payload)
      applyUpdatedDetail(updated)
      setEditingItemId(null)
      showNotice('success', 'Đã cập nhật giá và số suất Flash Sale.')
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể cập nhật biến thể Flash Sale.'))
      if ([400, 409].includes(error.response?.status)) {
        setDetailReloadKey((value) => value + 1)
        setListReloadKey((value) => value + 1)
      }
    } finally {
      setBusyAction(false)
    }
  }

  async function handleDeleteItem(item) {
    if (!selectedDetail || busyAction) return
    setItemError('')
    setFeedback(null)
    setBusyAction(true)
    try {
      await deleteFlashSaleItem(selectedDetail.id, item.id)
      setConfirmDeleteItemId(null)
      setDetailReloadKey((k) => k + 1)
      setListReloadKey((k) => k + 1)
      showNotice('success', `Đã gỡ biến thể khỏi đợt “${selectedDetail.name}”.`)
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể xóa biến thể khỏi Flash Sale.'))
      if ([400, 409].includes(error.response?.status)) {
        setDetailReloadKey((value) => value + 1)
        setListReloadKey((value) => value + 1)
      }
    } finally {
      setBusyAction(false)
    }
  }

  const selectedStatus = selectedDetail ? getCampaignStatus(selectedDetail, nowMs) : null
  const selectedCountdown =
    selectedDetail && selectedStatus?.key === 'running'
      ? formatCountdown(selectedDetail.endsAt, nowMs)
      : selectedDetail && selectedStatus?.key === 'upcoming'
        ? formatCountdown(selectedDetail.startsAt, nowMs)
        : null

  return (
    <div className="fs-admin-page">
      <AdminPageHeading
        title="Quản lý Flash Sale"
        description="Tạo đợt giảm giá theo khung giờ, chọn biến thể sản phẩm, kiểm soát giá sale và số suất bán."
        action={
          <div className="fs-heading-actions">
            <button
              className="adm-button adm-button-outline"
              onClick={() => {
                setListReloadKey((k) => k + 1)
                setDetailReloadKey((k) => k + 1)
              }}
              type="button"
            >
              <RefreshCw size={15} aria-hidden="true" />
              Làm mới
            </button>
            <button className="adm-button" onClick={openCreateCampaign} type="button">
              <Plus size={16} aria-hidden="true" />
              Tạo đợt Flash Sale
            </button>
          </div>
        }
      />

      {feedback && (
        <p
          className={`adm-message ${feedback.type === 'error' ? 'adm-message-error' : 'adm-message-success'}`}
          role={feedback.type === 'error' ? 'alert' : 'status'}
          style={{ marginBottom: 14 }}
        >
          {feedback.text}
        </p>
      )}

      <section className="adm-metrics fs-metrics" aria-label="Thống kê đợt Flash Sale trên trang hiện tại">
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><Zap size={18} /></span>
          <h2>Số đợt trên trang</h2>
          <strong>{stats.total}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon fs-icon-running" aria-hidden="true"><Clock size={18} /></span>
          <h2>Đang diễn ra (trang này)</h2>
          <strong>{stats.running}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon fs-icon-upcoming" aria-hidden="true"><CalendarClock size={18} /></span>
          <h2>Sắp diễn ra (trang này)</h2>
          <strong>{stats.upcoming}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><X size={18} /></span>
          <h2>Đã tắt / Kết thúc (trang này)</h2>
          <strong>{stats.other}</strong>
        </article>
      </section>

      {campaignFormOpen && (
        <section
          aria-label={editingCampaignId === null ? 'Tạo đợt Flash Sale mới' : 'Chỉnh sửa đợt Flash Sale'}
          className="adm-card fs-form-card"
        >
          <div className="adm-card-heading">
            <h2>{editingCampaignId === null ? 'Tạo đợt Flash Sale mới' : 'Chỉnh sửa đợt Flash Sale'}</h2>
            <button
              aria-label="Đóng biểu mẫu đợt Flash Sale"
              className="adm-button adm-button-outline adm-icon-button"
              onClick={() => setCampaignFormOpen(false)}
              type="button"
            >
              <X size={16} />
            </button>
          </div>
          <form onSubmit={handleSaveCampaign}>
            <div className="fs-form-grid">
              <div className="fs-field fs-span-full">
                <label htmlFor="fs-name">Tên đợt Flash Sale</label>
                <input
                  id="fs-name"
                  maxLength={200}
                  onChange={(e) => setCampaignForm((prev) => ({ ...prev, name: e.target.value }))}
                  placeholder="Ví dụ: Flash Sale Cuối Tuần 25/12"
                  required
                  type="text"
                  value={campaignForm.name}
                />
              </div>
              <div className="fs-field">
                <label htmlFor="fs-starts-at">Bắt đầu (giờ Việt Nam)</label>
                <input
                  id="fs-starts-at"
                  onChange={(e) => setCampaignForm((prev) => ({ ...prev, startsAt: e.target.value }))}
                  required
                  type="datetime-local"
                  value={campaignForm.startsAt}
                />
              </div>
              <div className="fs-field">
                <label htmlFor="fs-ends-at">Kết thúc (giờ Việt Nam)</label>
                <input
                  id="fs-ends-at"
                  onChange={(e) => setCampaignForm((prev) => ({ ...prev, endsAt: e.target.value }))}
                  required
                  type="datetime-local"
                  value={campaignForm.endsAt}
                />
              </div>
              <div className="fs-field fs-span-full">
                <label className="fs-checkbox-row" htmlFor="fs-active">
                  <input
                    checked={campaignForm.isActive}
                    id="fs-active"
                    onChange={(e) => setCampaignForm((prev) => ({ ...prev, isActive: e.target.checked }))}
                    type="checkbox"
                  />
                  <span>Kích hoạt đợt Flash Sale này</span>
                </label>
              </div>
            </div>

            {campaignError && (
              <p className="adm-message adm-message-error" role="alert">
                {campaignError}
              </p>
            )}

            <div className="fs-form-actions">
              <button className="adm-button" disabled={savingCampaign} type="submit">
                <Check size={16} aria-hidden="true" />
                {savingCampaign ? 'Đang lưu…' : editingCampaignId === null ? 'Tạo đợt' : 'Lưu thay đổi'}
              </button>
              <button
                className="adm-button adm-button-outline"
                onClick={() => setCampaignFormOpen(false)}
                type="button"
              >
                Hủy
              </button>
            </div>
          </form>
        </section>
      )}

      {listLoading && <p className="adm-message" role="status">Đang tải danh sách Flash Sale…</p>}

      {!listLoading && listState?.failed && (
        <div className="adm-card adm-empty" role="alert">
          <Zap size={32} />
          <h3>Không thể tải dữ liệu Flash Sale</h3>
          <p>{listState.errorMessage}</p>
          <button className="adm-button" onClick={() => setListReloadKey((k) => k + 1)} type="button">
            Thử lại
          </button>
        </div>
      )}

      {!listLoading && !listState?.failed && (
        <div className="fs-layout">
          <section className="adm-card" aria-label="Danh sách đợt Flash Sale">
            <h2>Danh sách đợt ({listState?.totalCount ?? filteredCampaigns.length})</h2>
            <div className="fs-sidebar-filters">
              <div className="fs-field">
                <label htmlFor="fs-search">Tìm theo tên đợt (trang hiện tại)</label>
                <div className="adm-search-field">
                  <Search size={15} aria-hidden="true" />
                  <input
                    id="fs-search"
                    onChange={(e) => setSearch(e.target.value)}
                    placeholder="Nhập tên đợt..."
                    type="search"
                    value={search}
                  />
                </div>
              </div>
              <div className="fs-field">
                <label htmlFor="fs-status">Trạng thái</label>
                <select
                  id="fs-status"
                  onChange={(e) => {
                    setStatusFilter(e.target.value)
                    setListPage(1)
                  }}
                  value={statusFilter}
                >
                  <option value="all">Tất cả trạng thái</option>
                  <option value="running">Đang diễn ra</option>
                  <option value="upcoming">Sắp diễn ra</option>
                  <option value="ended">Đã kết thúc</option>
                  <option value="inactive">Đang tắt</option>
                </select>
              </div>
            </div>

            {filteredCampaigns.length === 0 ? (
              <p className="adm-muted">Chưa có đợt Flash Sale phù hợp bộ lọc.</p>
            ) : (
              <div className="fs-campaign-list">
                {filteredCampaigns.map((campaign) => {
                  const status = getCampaignStatus(campaign, nowMs)
                  const selected = activeCampaignId === campaign.id
                  const hasSales = campaign.totalSold > 0
                  return (
                    <article
                      className={`fs-campaign-card ${selected ? 'is-selected' : ''}`}
                      key={campaign.id}
                      onClick={() => {
                        setSelectedCampaignId(campaign.id)
                        setEditingItemId(null)
                        setConfirmDeleteItemId(null)
                        setItemError('')
                      }}
                    >
                      <div className="fs-campaign-card-top">
                        <h3>{campaign.name}</h3>
                        <AdminBadge item={status} />
                      </div>
                      <div className="fs-campaign-meta">
                        <span>Bắt đầu: {formatFlashSaleTime(campaign.startsAt)}</span>
                        <span>Kết thúc: {formatFlashSaleTime(campaign.endsAt)}</span>
                        <span>{campaign.itemCount} biến thể · Đã bán {campaign.totalSold}/{campaign.totalQuantity}</span>
                      </div>
                      <div className="fs-campaign-actions" onClick={(e) => e.stopPropagation()}>
                        <button
                          className="adm-button adm-button-outline"
                          disabled={busyAction}
                          onClick={() => openEditCampaign(campaign)}
                          type="button"
                        >
                          <Pencil size={13} aria-hidden="true" />
                          Sửa
                        </button>
                        <button
                          className="adm-button adm-button-outline"
                          disabled={busyAction}
                          onClick={() => handleToggleCampaignActive(campaign)}
                          type="button"
                        >
                          {campaign.isActive ? 'Tạm tắt' : 'Bật lại'}
                        </button>
                        {confirmDeleteCampaignId === campaign.id ? (
                          <>
                            <button
                              className="adm-button adm-button-danger"
                              disabled={busyAction}
                              onClick={() => handleDeleteCampaign(campaign)}
                              type="button"
                            >
                              Xác nhận xóa
                            </button>
                            <button
                              className="adm-button adm-button-outline"
                              disabled={busyAction}
                              onClick={() => setConfirmDeleteCampaignId(null)}
                              type="button"
                            >
                              Hủy
                            </button>
                          </>
                        ) : (
                          <button
                            className="adm-button adm-button-outline"
                            disabled={busyAction || hasSales}
                            onClick={() => setConfirmDeleteCampaignId(campaign.id)}
                            title={hasSales ? 'Đợt đã có đơn hàng, chỉ có thể tạm tắt.' : 'Xóa đợt Flash Sale'}
                            type="button"
                          >
                            <Trash2 size={13} aria-hidden="true" />
                            Xóa
                          </button>
                        )}
                      </div>
                    </article>
                  )
                })}
              </div>
            )}

            {listState?.totalPages > 1 && (
              <div className="adm-pagination">
                <span>Trang {listState.page}/{listState.totalPages}</span>
                <nav aria-label="Phân trang đợt Flash Sale">
                  <button
                    aria-label="Trang trước"
                    className="adm-button adm-button-outline adm-icon-button"
                    disabled={listState.page <= 1}
                    onClick={() => setListPage((p) => Math.max(1, p - 1))}
                    type="button"
                  >
                    <ChevronLeft size={15} />
                  </button>
                  <button
                    aria-label="Trang sau"
                    className="adm-button adm-button-outline adm-icon-button"
                    disabled={listState.page >= listState.totalPages}
                    onClick={() => setListPage((p) => Math.min(listState.totalPages, p + 1))}
                    type="button"
                  >
                    <ChevronRight size={15} />
                  </button>
                </nav>
              </div>
            )}
          </section>

          <section className="adm-card" aria-label="Chi tiết biến thể trong đợt Flash Sale">
            {!activeCampaignId ? (
              <div className="adm-empty">
                <Zap size={32} />
                <h3>Chọn hoặc tạo đợt Flash Sale</h3>
                <p>Sau khi chọn đợt bên trái, bạn có thể thêm biến thể sản phẩm, giá sale và số suất.</p>
                <button className="adm-button" onClick={openCreateCampaign} type="button">
                  <Plus size={16} aria-hidden="true" />
                  Tạo đợt đầu tiên
                </button>
              </div>
            ) : detailLoading ? (
              <p className="adm-message" role="status">Đang tải chi tiết đợt Flash Sale…</p>
            ) : detailState?.failed ? (
              <div className="adm-empty" role="alert">
                <Zap size={32} />
                <h3>Không thể tải chi tiết đợt</h3>
                <p>{detailState.errorMessage}</p>
                <button className="adm-button" onClick={() => setDetailReloadKey((k) => k + 1)} type="button">
                  Thử lại
                </button>
              </div>
            ) : selectedDetail ? (
              <>
                <div className="adm-card-heading">
                  <div>
                    <h2>{selectedDetail.name}</h2>
                    <p className="adm-muted" style={{ marginTop: 4 }}>
                      {formatFlashSaleTime(selectedDetail.startsAt)} → {formatFlashSaleTime(selectedDetail.endsAt)}
                    </p>
                  </div>
                  <div className="fs-detail-badges">
                    {selectedCountdown && !selectedCountdown.expired && (
                      <span className={`fs-countdown-pill ${selectedStatus?.key === 'upcoming' ? 'is-upcoming' : ''}`}>
                        <Clock size={13} aria-hidden="true" />
                        {selectedStatus?.key === 'upcoming' ? 'Mở sau' : 'Còn'} {selectedCountdown.label}
                      </span>
                    )}
                    <AdminBadge item={selectedStatus} />
                  </div>
                </div>

                <form className="fs-add-item-box" onSubmit={handleAddItem}>
                  <h3>Thêm sản phẩm / biến thể vào đợt</h3>
                  {productsError && (
                    <div className="adm-message adm-message-error" role="alert">
                      <p>{productsError}</p>
                      <button className="adm-button adm-button-outline" type="button" onClick={() => { setProductsError(''); setPickerReload((value) => value + 1) }}>Tải lại sản phẩm</button>
                    </div>
                  )}
                  <div className="fs-item-form-grid">
                    <div className="fs-field fs-span-full">
                      <label htmlFor="fs-product-search">Tìm nhanh sản phẩm hoặc SKU</label>
                      <div className="adm-search-field">
                        <Search size={15} aria-hidden="true" />
                        <input
                          id="fs-product-search"
                          onChange={(e) => setProductSearch(e.target.value)}
                          placeholder="Gõ tên sản phẩm hoặc mã SKU để lọc nhanh..."
                          type="search"
                          value={productSearch}
                        />
                      </div>
                    </div>
                    <div className="fs-field">
                      <label htmlFor="fs-product">Sản phẩm</label>
                      <select
                        id="fs-product"
                        onChange={(e) => handleSelectProduct(e.target.value)}
                        value={itemProductId}
                      >
                        <option value="">— Chọn sản phẩm ({filteredProducts.length}) —</option>
                        {filteredProducts.map((product) => (
                          <option key={product.id} value={product.id}>
                            {product.name}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="fs-field">
                      <label htmlFor="fs-variant">Biến thể</label>
                      <select
                        disabled={!selectedProduct}
                        id="fs-variant"
                        onChange={(e) => handleSelectVariant(e.target.value)}
                        value={itemVariantId}
                      >
                        <option value="">— Chọn biến thể —</option>
                        {variantOptions.map((variant) => {
                          const alreadyAdded = existingVariantIds.has(variant.id)
                          return (
                            <option key={variant.id} value={variant.id}>
                              {variant.name} ({variant.sku}) — {formatVnd(variant.price)} · Kho {variant.stockQuantity}
                              {alreadyAdded ? ' (đã có trong đợt)' : ''}
                            </option>
                          )
                        })}
                      </select>
                    </div>
                    <div className="fs-field">
                      <label htmlFor="fs-sale-price">Giá Flash Sale (VND)</label>
                      <input
                        id="fs-sale-price"
                        min={1}
                        onChange={(e) => setItemSalePrice(e.target.value)}
                        placeholder="Ví dụ: 18990000"
                        step={1}
                        type="number"
                        value={itemSalePrice}
                      />
                      {selectedVariant && (
                        <small className={Number(itemSalePrice) >= selectedVariant.price ? 'is-error' : ''}>
                          Giá gốc: {formatVnd(selectedVariant.price)}
                          {previewDiscount ? ` · Giảm ${previewDiscount}%` : ''}
                        </small>
                      )}
                    </div>
                    <div className="fs-field">
                      <label htmlFor="fs-quantity">Số suất sale</label>
                      <input
                        id="fs-quantity"
                        max={100000}
                        min={1}
                        onChange={(e) => setItemQuantity(e.target.value)}
                        step={1}
                        type="number"
                        value={itemQuantity}
                      />
                      {selectedVariant && (
                        <small className={qtyExceedsStock ? 'is-warning' : ''}>
                          Tồn kho hiện tại: {selectedVariant.stockQuantity}
                          {qtyExceedsStock ? ' (lớn hơn tồn kho hiện tại)' : ''}
                        </small>
                      )}
                    </div>
                  </div>

                  {itemError && (
                    <p className="adm-message adm-message-error" role="alert">
                      {itemError}
                    </p>
                  )}

                  <div className="fs-form-actions">
                    <button
                      className="adm-button"
                      disabled={savingItem || !itemVariantId}
                      type="submit"
                    >
                      <Plus size={15} aria-hidden="true" />
                      {savingItem ? 'Đang thêm…' : 'Thêm vào đợt sale'}
                    </button>
                  </div>
                </form>

                <div className="fs-items-section">
                  <div className="adm-card-heading">
                    <h2>Biến thể trong đợt ({selectedDetail.items.length})</h2>
                  </div>
                  {selectedDetail.items.length === 0 ? (
                    <p className="adm-muted">Chưa có biến thể nào trong đợt Flash Sale này.</p>
                  ) : (
                    <table className="adm-orders-table">
                      <thead>
                        <tr>
                          <th>Sản phẩm / Biến thể</th>
                          <th className="adm-table-money">Giá gốc</th>
                          <th className="adm-table-money">Giá sale</th>
                          <th>Tiến độ bán</th>
                          <th className="adm-table-action">Thao tác</th>
                        </tr>
                      </thead>
                      <tbody>
                        {selectedDetail.items.map((item) => {
                          const isEditing = editingItemId === item.id
                          const discount = item.discountPercent || calcDiscountPercent(item.salePrice, item.originalPrice)
                          const hasSales = item.soldCount > 0
                          return (
                            <tr key={item.id}>
                              <td data-label="Sản phẩm">
                                <div className="fs-inline-product">
                                  <AdminProductThumb image={item.imageUrl} />
                                  <div>
                                    <strong>{item.productName}</strong>
                                    <small>{item.variantName || '—'}{item.sku ? ` · ${item.sku}` : ''}</small>
                                  </div>
                                </div>
                              </td>
                              <td className="adm-table-money" data-label="Giá gốc">
                                <del className="adm-muted">{formatVnd(item.originalPrice)}</del>
                              </td>
                              <td className="adm-table-money" data-label="Giá sale">
                                {isEditing ? (
                                  <input
                                    aria-label={`Giá sale mới cho ${item.productName}`}
                                    className="fs-inline-input"
                                    min={1}
                                    onChange={(e) => setEditItemPrice(e.target.value)}
                                    step={1}
                                    type="number"
                                    value={editItemPrice}
                                  />
                                ) : (
                                  <div>
                                    <span className="fs-sale-price">{formatVnd(item.salePrice)}</span>
                                    {discount ? <small>-{discount}%</small> : null}
                                  </div>
                                )}
                              </td>
                              <td data-label="Tiến độ bán">
                                {isEditing ? (
                                  <input
                                    aria-label={`Số suất mới cho ${item.productName}`}
                                    className="fs-inline-input"
                                    max={100000}
                                    min={Math.max(1, item.soldCount)}
                                    onChange={(e) => setEditItemQuantity(e.target.value)}
                                    step={1}
                                    type="number"
                                    value={editItemQuantity}
                                  />
                                ) : (
                                  <div>
                                    <span>Đã bán {item.soldCount}/{item.quantity}</span>
                                    <small>Còn mua được: {item.remaining} (Kho: {item.stockQuantity})</small>
                                    <progress
                                      className="fs-stock-progress"
                                      max={Math.max(1, item.quantity)}
                                      value={Math.min(item.soldCount, item.quantity)}
                                    />
                                  </div>
                                )}
                              </td>
                              <td className="adm-table-action" data-label="Thao tác">
                                <div className="fs-row-actions">
                                  {isEditing ? (
                                    <>
                                      <button
                                        className="adm-button"
                                        disabled={busyAction}
                                        onClick={() => handleSaveEditItem(item)}
                                        type="button"
                                      >
                                        Lưu
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
                                        disabled={busyAction}
                                        onClick={() => {
                                          setEditingItemId(null)
                                          setItemError('')
                                        }}
                                        type="button"
                                      >
                                        Hủy
                                      </button>
                                    </>
                                  ) : confirmDeleteItemId === item.id ? (
                                    <>
                                      <button
                                        className="adm-button adm-button-danger"
                                        disabled={busyAction}
                                        onClick={() => handleDeleteItem(item)}
                                        type="button"
                                      >
                                        Xóa
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
                                        disabled={busyAction}
                                        onClick={() => setConfirmDeleteItemId(null)}
                                        type="button"
                                      >
                                        Hủy
                                      </button>
                                    </>
                                  ) : (
                                    <>
                                      <button
                                        className="adm-button adm-button-outline"
                                        disabled={busyAction}
                                        onClick={() => startEditItem(item)}
                                        type="button"
                                      >
                                        Sửa
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
                                        disabled={busyAction || hasSales}
                                        onClick={() => setConfirmDeleteItemId(item.id)}
                                        title={hasSales ? 'Biến thể đã bán suất, không thể gỡ.' : 'Gỡ khỏi đợt'}
                                        type="button"
                                      >
                                        Gỡ
                                      </button>
                                    </>
                                  )}
                                </div>
                              </td>
                            </tr>
                          )
                        })}
                      </tbody>
                    </table>
                  )}
                </div>
              </>
            ) : null}
          </section>
        </div>
      )}
    </div>
  )
}
