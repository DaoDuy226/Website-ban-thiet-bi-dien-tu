import { useEffect, useMemo, useState } from 'react'
import {
  CalendarClock,
  Check,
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
  addFlashSaleItem,
  createFlashSaleCampaign,
  deleteFlashSaleCampaign,
  deleteFlashSaleItem,
  fetchAdminFlashSales,
  fetchCatalogProductsForPicker,
  resetDemoFlashSales,
  updateFlashSaleCampaign,
  updateFlashSaleItem,
} from '../services/flashSaleService'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import {
  extractApiError,
  formatCountdown,
  formatFlashSaleTime,
  fromDateTimeLocalInput,
  getCampaignStatus,
  timeRangesOverlap,
  toDateTimeLocalInput,
  validateFlashSaleCampaign,
  validateFlashSaleItem,
} from '../utils/flashSale'
import '../styles/flashSale.css'

function buildDefaultCampaignForm() {
  const start = new Date()
  start.setMinutes(0, 0, 0)
  start.setHours(start.getHours() + 1)
  const end = new Date(start.getTime() + 12 * 3600 * 1000)
  return {
    name: '',
    startsAt: toDateTimeLocalInput(start),
    endsAt: toDateTimeLocalInput(end),
    isActive: true,
  }
}

export default function AdminFlashSalesPage() {
  const [reloadKey, setReloadKey] = useState(0)
  const [dataState, setDataState] = useState(null)
  const [products, setProducts] = useState([])
  const [productsError, setProductsError] = useState('')
  const [nowMs, setNowMs] = useState(() => Date.now())

  const [search, setSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState('all')
  const [selectedCampaignId, setSelectedCampaignId] = useState(null)

  const [campaignFormOpen, setCampaignFormOpen] = useState(false)
  const [editingCampaignId, setEditingCampaignId] = useState(null)
  const [campaignForm, setCampaignForm] = useState(() => buildDefaultCampaignForm())
  const [campaignError, setCampaignError] = useState('')
  const [feedback, setFeedback] = useState(null)
  const [savingCampaign, setSavingCampaign] = useState(false)
  const [confirmDeleteCampaignId, setConfirmDeleteCampaignId] = useState(null)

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
      .catch(() => {
        if (!controller.signal.aborted) {
          setProductsError('Không tải được danh sách sản phẩm/biến thể từ API.')
        }
      })
    return () => controller.abort()
  }, [reloadKey])

  useEffect(() => {
    const controller = new AbortController()
    fetchAdminFlashSales(controller.signal)
      .then((res) => {
        if (!controller.signal.aborted) {
          setDataState({ ...res, failed: false, reloadKey })
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setDataState({
            source: 'api',
            campaigns: [],
            failed: true,
            errorMessage: extractApiError(error, 'Không tải được danh sách Flash Sale.'),
            reloadKey,
          })
        }
      })
    return () => controller.abort()
  }, [reloadKey])

  useEffect(() => {
    const timer = window.setInterval(() => setNowMs(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])

  const source = dataState?.source ?? 'api'
  const loading = !dataState || dataState.reloadKey !== reloadKey
  const campaigns = useMemo(() => dataState?.campaigns ?? [], [dataState])

  const stats = useMemo(() => {
    let active = 0
    let upcoming = 0
    let inactiveOrEnded = 0
    for (const campaign of campaigns) {
      const status = getCampaignStatus(campaign, nowMs).key
      if (status === 'active') active += 1
      else if (status === 'upcoming') upcoming += 1
      else inactiveOrEnded += 1
    }
    return { total: campaigns.length, active, upcoming, inactiveOrEnded }
  }, [campaigns, nowMs])

  const filteredCampaigns = useMemo(() => {
    const q = search.trim().toLocaleLowerCase('vi')
    return campaigns.filter((campaign) => {
      const statusKey = getCampaignStatus(campaign, nowMs).key
      if (statusFilter !== 'all' && statusKey !== statusFilter) return false
      if (!q) return true
      return campaign.name.toLocaleLowerCase('vi').includes(q)
    })
  }, [campaigns, search, statusFilter, nowMs])

  const selectedCampaign = useMemo(() => {
    return (
      filteredCampaigns.find((item) => item.id === selectedCampaignId) ??
      campaigns.find((item) => item.id === selectedCampaignId) ??
      filteredCampaigns[0] ??
      null
    )
  }, [filteredCampaigns, campaigns, selectedCampaignId])

  const selectedProduct = useMemo(
    () => products.find((p) => String(p.id) === String(itemProductId)) ?? null,
    [products, itemProductId],
  )
  const variantOptions = useMemo(() => selectedProduct?.variants ?? [], [selectedProduct])
  const selectedVariant = useMemo(
    () => variantOptions.find((v) => String(v.id) === String(itemVariantId)) ?? null,
    [variantOptions, itemVariantId],
  )

  const previewDiscount = selectedVariant
    ? calcDiscountPercent(Number(itemSalePrice), selectedVariant.price)
    : null
  const qtyExceedsStock = Boolean(
    selectedVariant &&
      Number.isInteger(Number(itemQuantity)) &&
      Number(itemQuantity) > selectedVariant.stockQuantity,
  )

  function setCampaignsLocal(updater) {
    setDataState((prev) => {
      if (!prev) return prev
      const nextCampaigns = typeof updater === 'function' ? updater(prev.campaigns) : updater
      return { ...prev, campaigns: nextCampaigns }
    })
  }

  function showNotice(type, text) {
    setFeedback({ type, text })
  }

  function openCreateCampaign() {
    setEditingCampaignId(null)
    setCampaignForm(buildDefaultCampaignForm())
    setCampaignError('')
    setCampaignFormOpen(true)
  }

  function openEditCampaign(campaign) {
    setEditingCampaignId(campaign.id)
    setCampaignForm({
      name: campaign.name,
      startsAt: toDateTimeLocalInput(campaign.startsAt),
      endsAt: toDateTimeLocalInput(campaign.endsAt),
      isActive: campaign.isActive,
    })
    setCampaignError('')
    setCampaignFormOpen(true)
  }

  function checkCampaignOverlap(targetCampaignId, nextStartsAt, nextEndsAt, nextIsActive, items) {
    if (!nextIsActive || !items?.length) return ''
    const variantIds = new Set(items.map((item) => item.productVariantId))
    const conflict = campaigns.find(
      (other) =>
        other.id !== targetCampaignId &&
        other.isActive &&
        timeRangesOverlap(nextStartsAt, nextEndsAt, other.startsAt, other.endsAt) &&
        (other.items || []).some((item) => variantIds.has(item.productVariantId)),
    )
    return conflict
      ? `Khoảng thời gian này chồng với đợt “${conflict.name}” cho cùng biến thể sản phẩm.`
      : ''
  }

  async function handleSaveCampaign(event) {
    event.preventDefault()
    setCampaignError('')
    setFeedback(null)

    const isoPayload = {
      name: campaignForm.name.trim(),
      startsAt: fromDateTimeLocalInput(campaignForm.startsAt),
      endsAt: fromDateTimeLocalInput(campaignForm.endsAt),
      isActive: Boolean(campaignForm.isActive),
    }

    const validationMsg = validateFlashSaleCampaign(isoPayload)
    if (validationMsg) {
      setCampaignError(validationMsg)
      return
    }

    if (editingCampaignId !== null) {
      const existing = campaigns.find((c) => c.id === editingCampaignId)
      const overlapMsg = checkCampaignOverlap(
        editingCampaignId,
        isoPayload.startsAt,
        isoPayload.endsAt,
        isoPayload.isActive,
        existing?.items,
      )
      if (overlapMsg && source === 'demo') {
        setCampaignError(overlapMsg)
        return
      }
    }

    setSavingCampaign(true)
    try {
      if (editingCampaignId === null) {
        const created = await createFlashSaleCampaign(isoPayload, source)
        setCampaignsLocal((list) => [created, ...list])
        setSelectedCampaignId(created.id)
        showNotice('success', `Đã tạo đợt Flash Sale “${created.name}”.`)
      } else {
        const updated = await updateFlashSaleCampaign(editingCampaignId, isoPayload, source)
        setCampaignsLocal((list) => list.map((item) => (item.id === editingCampaignId ? updated : item)))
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
    setFeedback(null)
    const payload = {
      name: campaign.name,
      startsAt: campaign.startsAt,
      endsAt: campaign.endsAt,
      isActive: !campaign.isActive,
    }
    if (!campaign.isActive && source === 'demo') {
      const overlapMsg = checkCampaignOverlap(
        campaign.id,
        payload.startsAt,
        payload.endsAt,
        true,
        campaign.items,
      )
      if (overlapMsg) {
        showNotice('error', overlapMsg)
        return
      }
    }
    try {
      const updated = await updateFlashSaleCampaign(campaign.id, payload, source)
      setCampaignsLocal((list) => list.map((item) => (item.id === campaign.id ? updated : item)))
      showNotice(
        'success',
        updated.isActive ? `Đã bật đợt “${updated.name}”.` : `Đã tạm tắt đợt “${updated.name}”.`,
      )
    } catch (error) {
      showNotice('error', extractApiError(error, 'Không thể đổi trạng thái đợt Flash Sale.'))
    }
  }

  async function handleDeleteCampaign(campaign) {
    setFeedback(null)
    try {
      await deleteFlashSaleCampaign(campaign.id, source)
      setCampaignsLocal((list) => list.filter((item) => item.id !== campaign.id))
      if (selectedCampaignId === campaign.id) setSelectedCampaignId(null)
      setConfirmDeleteCampaignId(null)
      showNotice('success', `Đã xóa đợt “${campaign.name}”.`)
    } catch (error) {
      showNotice('error', extractApiError(error, 'Không thể xóa đợt Flash Sale.'))
    }
  }

  function handleSelectProduct(nextProductId) {
    setItemProductId(nextProductId)
    setItemError('')
    const product = products.find((p) => String(p.id) === String(nextProductId))
    const firstVariant = product?.variants?.[0]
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
    if (!selectedCampaign) return
    setItemError('')
    setFeedback(null)

    const payload = {
      productVariantId: Number(itemVariantId),
      salePrice: Number(itemSalePrice),
      quantity: Number(itemQuantity),
    }
    const validationMsg = validateFlashSaleItem(
      payload,
      selectedVariant?.price,
      campaigns,
      selectedCampaign.id,
    )
    if (validationMsg) {
      setItemError(validationMsg)
      return
    }

    setSavingItem(true)
    try {
      const created = await addFlashSaleItem(
        selectedCampaign.id,
        payload,
        {
          productId: selectedProduct?.id ?? null,
          productName: selectedProduct?.name ?? '',
          productSlug: selectedProduct?.slug ?? '',
          variantName: selectedVariant?.name ?? '',
          sku: selectedVariant?.sku ?? '',
          thumbnailUrl: selectedVariant?.imageUrl || selectedProduct?.thumbnailUrl || null,
          price: selectedVariant?.price ?? 0,
          stockQuantity: selectedVariant?.stockQuantity ?? null,
        },
        source,
      )
      setCampaignsLocal((list) =>
        list.map((campaign) =>
          campaign.id === selectedCampaign.id
            ? { ...campaign, items: [...campaign.items, created] }
            : campaign,
        ),
      )
      setItemProductId('')
      setItemVariantId('')
      setItemSalePrice('')
      setItemQuantity('10')
      showNotice('success', `Đã thêm biến thể “${created.variantName || created.sku}” vào đợt sale.`)
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể thêm biến thể vào Flash Sale.'))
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
    if (!selectedCampaign) return
    setItemError('')
    setFeedback(null)

    const payload = {
      productVariantId: item.productVariantId,
      salePrice: Number(editItemPrice),
      quantity: Number(editItemQuantity),
    }
    const validationMsg = validateFlashSaleItem(
      payload,
      item.originalPrice,
      campaigns,
      selectedCampaign.id,
      item.id,
    )
    if (validationMsg) {
      setItemError(validationMsg)
      return
    }
    if (Number(editItemQuantity) < item.soldCount) {
      setItemError(`Số lượng không thể nhỏ hơn số đã bán (${item.soldCount}).`)
      return
    }

    try {
      const updated = await updateFlashSaleItem(
        selectedCampaign.id,
        item.id,
        payload,
        item.originalPrice,
        source,
      )
      setCampaignsLocal((list) =>
        list.map((campaign) =>
          campaign.id === selectedCampaign.id
            ? {
                ...campaign,
                items: campaign.items.map((entry) => (entry.id === item.id ? updated : entry)),
              }
            : campaign,
        ),
      )
      setEditingItemId(null)
      showNotice('success', 'Đã cập nhật giá/số lượng Flash Sale.')
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể cập nhật biến thể Flash Sale.'))
    }
  }

  async function handleDeleteItem(item) {
    if (!selectedCampaign) return
    setItemError('')
    setFeedback(null)
    try {
      await deleteFlashSaleItem(selectedCampaign.id, item.id, source)
      setCampaignsLocal((list) =>
        list.map((campaign) =>
          campaign.id === selectedCampaign.id
            ? { ...campaign, items: campaign.items.filter((entry) => entry.id !== item.id) }
            : campaign,
        ),
      )
      setConfirmDeleteItemId(null)
      showNotice('success', `Đã gỡ biến thể khỏi đợt “${selectedCampaign.name}”.`)
    } catch (error) {
      setItemError(extractApiError(error, 'Không thể xóa biến thể khỏi Flash Sale.'))
    }
  }

  async function handleResetDemo() {
    const seeded = await resetDemoFlashSales(products)
    setCampaignsLocal(seeded)
    setSelectedCampaignId(seeded[0]?.id ?? null)
    showNotice('success', 'Đã đặt lại dữ liệu mẫu Flash Sale.')
  }

  const selectedStatus = selectedCampaign ? getCampaignStatus(selectedCampaign, nowMs) : null
  const selectedCountdown =
    selectedCampaign && selectedStatus?.key === 'active'
      ? formatCountdown(selectedCampaign.endsAt, nowMs)
      : null

  return (
    <div>
      <AdminPageHeading
        title="Quản lý Flash Sale"
        description="Tạo đợt giảm giá theo thời gian, gán biến thể sản phẩm, kiểm soát giá sale và số suất bán."
        action={
          <button className="adm-button" onClick={openCreateCampaign} type="button">
            <Plus size={16} aria-hidden="true" />
            Tạo đợt Flash Sale
          </button>
        }
      />

      {source === 'demo' && !loading && (
        <div className="fs-demo-banner" role="status">
          <span>
            <strong>Chế độ dữ liệu mẫu:</strong> chưa kết nối được API <code>/api/admin/flash-sales</code>.
            Mọi thay đổi hiện được lưu tạm trên trình duyệt để kiểm thử giao diện.
          </span>
          <div className="fs-demo-banner-actions">
            <button
              className="adm-button adm-button-outline"
              onClick={() => setReloadKey((k) => k + 1)}
              type="button"
            >
              <RefreshCw size={14} aria-hidden="true" />
              Thử kết nối lại API
            </button>
            <button className="adm-button adm-button-outline" onClick={handleResetDemo} type="button">
              Đặt lại dữ liệu mẫu
            </button>
          </div>
        </div>
      )}

      {feedback && (
        <p
          className={`adm-message ${feedback.type === 'error' ? 'adm-message-error' : 'adm-message-success'}`}
          role={feedback.type === 'error' ? 'alert' : 'status'}
          style={{ marginBottom: 14 }}
        >
          {feedback.text}
        </p>
      )}

      <section className="adm-metrics fs-metrics" aria-label="Tổng quan Flash Sale">
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><Zap size={18} /></span>
          <h2>Tổng số đợt</h2>
          <strong>{stats.total}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><Clock size={18} /></span>
          <h2>Đang diễn ra</h2>
          <strong>{stats.active}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><CalendarClock size={18} /></span>
          <h2>Sắp diễn ra</h2>
          <strong>{stats.upcoming}</strong>
        </article>
        <article className="adm-card adm-metric">
          <span className="adm-metric-icon" aria-hidden="true"><X size={18} /></span>
          <h2>Đã tắt / Kết thúc</h2>
          <strong>{stats.inactiveOrEnded}</strong>
        </article>
      </section>

      {campaignFormOpen && (
        <section className="adm-card fs-form-card" aria-label={editingCampaignId === null ? 'Tạo đợt Flash Sale mới' : 'Chỉnh sửa đợt Flash Sale'}>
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
                  maxLength={150}
                  onChange={(e) => setCampaignForm((prev) => ({ ...prev, name: e.target.value }))}
                  placeholder="Ví dụ: Flash Sale Cuối Tuần 20/12"
                  required
                  type="text"
                  value={campaignForm.name}
                />
              </div>
              <div className="fs-field">
                <label htmlFor="fs-starts-at">Bắt đầu</label>
                <input
                  id="fs-starts-at"
                  onChange={(e) => setCampaignForm((prev) => ({ ...prev, startsAt: e.target.value }))}
                  required
                  type="datetime-local"
                  value={campaignForm.startsAt}
                />
              </div>
              <div className="fs-field">
                <label htmlFor="fs-ends-at">Kết thúc</label>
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

      {loading && <p className="adm-message" role="status">Đang tải danh sách Flash Sale…</p>}

      {!loading && dataState?.failed && (
        <div className="adm-card adm-empty" role="alert">
          <Zap size={32} />
          <h3>Không thể tải dữ liệu Flash Sale</h3>
          <p>{dataState.errorMessage}</p>
          <button className="adm-button" onClick={() => setReloadKey((k) => k + 1)} type="button">
            Thử lại
          </button>
        </div>
      )}

      {!loading && !dataState?.failed && (
        <div className="fs-layout">
          <section className="adm-card" aria-label="Danh sách đợt Flash Sale">
            <h2>Danh sách đợt ({filteredCampaigns.length})</h2>
            <div className="fs-toolbar" style={{ gridTemplateColumns: '1fr', marginTop: 12 }}>
              <div className="fs-field">
                <label htmlFor="fs-search">Tìm theo tên đợt</label>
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
                  onChange={(e) => setStatusFilter(e.target.value)}
                  value={statusFilter}
                >
                  <option value="all">Tất cả trạng thái</option>
                  <option value="active">Đang diễn ra</option>
                  <option value="upcoming">Sắp diễn ra</option>
                  <option value="ended">Đã kết thúc</option>
                  <option value="disabled">Đang tắt</option>
                </select>
              </div>
            </div>

            {filteredCampaigns.length === 0 ? (
              <p className="adm-muted">Chưa có đợt Flash Sale phù hợp bộ lọc.</p>
            ) : (
              <div className="fs-campaign-list">
                {filteredCampaigns.map((campaign) => {
                  const status = getCampaignStatus(campaign, nowMs)
                  const selected = selectedCampaign?.id === campaign.id
                  const totalSold = campaign.items.reduce((sum, item) => sum + item.soldCount, 0)
                  const totalQty = campaign.items.reduce((sum, item) => sum + item.quantity, 0)
                  return (
                    <article
                      className={`fs-campaign-card ${selected ? 'is-selected' : ''}`}
                      key={campaign.id}
                      onClick={() => {
                        setSelectedCampaignId(campaign.id)
                        setEditingItemId(null)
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
                        <span>{campaign.items.length} biến thể · Đã bán {totalSold}/{totalQty}</span>
                      </div>
                      <div className="fs-campaign-actions" onClick={(e) => e.stopPropagation()}>
                        <button
                          className="adm-button adm-button-outline"
                          onClick={() => openEditCampaign(campaign)}
                          type="button"
                        >
                          <Pencil size={13} aria-hidden="true" />
                          Sửa
                        </button>
                        <button
                          className="adm-button adm-button-outline"
                          onClick={() => handleToggleCampaignActive(campaign)}
                          type="button"
                        >
                          {campaign.isActive ? 'Tạm tắt' : 'Bật lại'}
                        </button>
                        {confirmDeleteCampaignId === campaign.id ? (
                          <>
                            <button
                              className="adm-button adm-button-danger"
                              onClick={() => handleDeleteCampaign(campaign)}
                              type="button"
                            >
                              Xác nhận xóa
                            </button>
                            <button
                              className="adm-button adm-button-outline"
                              onClick={() => setConfirmDeleteCampaignId(null)}
                              type="button"
                            >
                              Hủy
                            </button>
                          </>
                        ) : (
                          <button
                            className="adm-button adm-button-outline"
                            onClick={() => setConfirmDeleteCampaignId(campaign.id)}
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
          </section>

          <section className="adm-card" aria-label="Chi tiết biến thể trong đợt Flash Sale">
            {!selectedCampaign ? (
              <div className="adm-empty">
                <Zap size={32} />
                <h3>Chọn hoặc tạo đợt Flash Sale</h3>
                <p>Sau khi chọn đợt bên trái, bạn có thể thêm biến thể sản phẩm, giá sale và số lượng.</p>
                <button className="adm-button" onClick={openCreateCampaign} type="button">
                  <Plus size={16} aria-hidden="true" />
                  Tạo đợt đầu tiên
                </button>
              </div>
            ) : (
              <>
                <div className="adm-card-heading">
                  <div>
                    <h2>{selectedCampaign.name}</h2>
                    <p className="adm-muted" style={{ marginTop: 4 }}>
                      {formatFlashSaleTime(selectedCampaign.startsAt)} → {formatFlashSaleTime(selectedCampaign.endsAt)}
                    </p>
                  </div>
                  <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 8 }}>
                    {selectedCountdown && (
                      <span className="fs-countdown-pill">
                        <Clock size={13} aria-hidden="true" />
                        Còn {selectedCountdown.label}
                      </span>
                    )}
                    <AdminBadge item={selectedStatus} />
                  </div>
                </div>

                <form className="fs-add-item-box" onSubmit={handleAddItem}>
                  <h3>Thêm sản phẩm / biến thể vào đợt</h3>
                  {productsError && (
                    <p className="adm-message adm-message-error" role="alert">{productsError}</p>
                  )}
                  <div className="fs-item-form-grid">
                    <div className="fs-field">
                      <label htmlFor="fs-product">Sản phẩm</label>
                      <select
                        id="fs-product"
                        onChange={(e) => handleSelectProduct(e.target.value)}
                        value={itemProductId}
                      >
                        <option value="">— Chọn sản phẩm —</option>
                        {products.map((product) => (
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
                        {variantOptions.map((variant) => (
                          <option key={variant.id} value={variant.id}>
                            {variant.name} ({variant.sku}) — {formatVnd(variant.price)} · Kho {variant.stockQuantity}
                          </option>
                        ))}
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

                <div style={{ marginTop: 18 }}>
                  <div className="adm-card-heading">
                    <h2>Biến thể trong đợt ({selectedCampaign.items.length})</h2>
                  </div>
                  {selectedCampaign.items.length === 0 ? (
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
                        {selectedCampaign.items.map((item) => {
                          const isEditing = editingItemId === item.id
                          const discount = calcDiscountPercent(item.salePrice, item.originalPrice)
                          const remaining = Math.max(0, item.remainingQuantity ?? item.quantity - item.soldCount)
                          return (
                            <tr key={item.id}>
                              <td data-label="Sản phẩm">
                                <div className="fs-inline-product">
                                  <AdminProductThumb image={item.thumbnailUrl} />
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
                                    {discount && <small>-{discount}%</small>}
                                  </div>
                                )}
                              </td>
                              <td data-label="Tiến độ bán">
                                {isEditing ? (
                                  <input
                                    aria-label={`Số lượng mới cho ${item.productName}`}
                                    className="fs-inline-input"
                                    min={Math.max(1, item.soldCount)}
                                    onChange={(e) => setEditItemQuantity(e.target.value)}
                                    step={1}
                                    type="number"
                                    value={editItemQuantity}
                                  />
                                ) : (
                                  <div>
                                    <span>Đã bán {item.soldCount}/{item.quantity}</span>
                                    <small>Còn lại: {remaining}</small>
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
                                        onClick={() => handleSaveEditItem(item)}
                                        type="button"
                                      >
                                        Lưu
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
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
                                        onClick={() => handleDeleteItem(item)}
                                        type="button"
                                      >
                                        Xóa
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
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
                                        onClick={() => startEditItem(item)}
                                        type="button"
                                      >
                                        Sửa
                                      </button>
                                      <button
                                        className="adm-button adm-button-outline"
                                        onClick={() => setConfirmDeleteItemId(item.id)}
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
            )}
          </section>
        </div>
      )}
    </div>
  )
}
