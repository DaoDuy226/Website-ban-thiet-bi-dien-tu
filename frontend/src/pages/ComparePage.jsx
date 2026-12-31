import { Fragment, useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowLeftRight,
  ChevronRight,
  Plus,
  RotateCcw,
  Search,
  ShoppingCart,
  Sparkles,
  Star,
  Trash2,
  X,
  Zap,
} from 'lucide-react'
import { Link, useOutletContext, useSearchParams } from 'react-router-dom'
import { toast } from 'react-toastify'
import SpecTooltip from '../components/detail/SpecTooltip'
import TrueScaleComparator from '../components/detail/TrueScaleComparator'
import { useDialogFocus } from '../components/useDialogFocus'
import { fetchCatalogFromApi, getDefaultFilters } from '../services/catalogService'
import {
  COMPARE_PRESETS,
  fetchComparePresetProducts,
  fetchProductCompareData,
  getComparisonMatrix,
} from '../services/productDetailService'
import { getVariantPricing } from '../utils/flashSale'
import { formatVnd } from '../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'
import {
  clearCompareItems,
  getCompareItems,
  MAX_COMPARE_ITEMS,
  removeCompareItem,
  setCompareItems,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
} from '../utils/productStorage'
import '../styles/catalog.css'
import '../styles/productPages.css'

function parseIdsParam(raw) {
  if (!raw) return []
  const seen = new Set()
  const ids = []
  for (const part of String(raw).split(',')) {
    const num = Number(part.trim())
    if (Number.isInteger(num) && num > 0 && !seen.has(num)) {
      seen.add(num)
      ids.push(num)
      if (ids.length >= MAX_COMPARE_ITEMS) break
    }
  }
  return ids
}

function ComparePage() {
  const outlet = useOutletContext()
  const [searchParams, setSearchParams] = useSearchParams()
  const [compareEntries, setCompareEntries] = useState(() => {
    const urlIds = parseIdsParam(searchParams.get('ids'))
    if (urlIds.length > 0) {
      const existingById = new Map(getCompareItems().map((item) => [item.id, item]))
      const entries = urlIds.map((id) => existingById.get(id) ?? { id, name: '', slug: '' })
      return setCompareItems(entries)
    }
    return getCompareItems()
  })
  const [compareState, setCompareState] = useState(null)
  const [retry, setRetry] = useState(0)
  const [onlyDiff, setOnlyDiff] = useState(false)
  const [pickerOpen, setPickerOpen] = useState(false)
  const pickerRef = useRef(null)
  useDialogFocus(pickerRef, pickerOpen)
  const [pickerQuery, setPickerQuery] = useState('')
  const [pickerState, setPickerState] = useState(null)
  const [failedImages, setFailedImages] = useState(() => new Set())
  const productImgRefs = useRef(new Map())
  const presetAbortRef = useRef(null)
  const compareEntriesRef = useRef(compareEntries)

  const compareIds = useMemo(() => compareEntries.map((entry) => entry.id), [compareEntries])
  const compareIdsKey = compareIds.join(',')

  useEffect(() => {
    compareEntriesRef.current = compareEntries
  }, [compareEntries])

  useEffect(() => () => {
    presetAbortRef.current?.abort()
  }, [])

  useEffect(() => {
    const currentUrlIds = searchParams.get('ids') || ''
    if (currentUrlIds === compareIdsKey) return
    const next = new URLSearchParams(searchParams)
    if (compareIdsKey) next.set('ids', compareIdsKey)
    else next.delete('ids')
    setSearchParams(next, { replace: true })
  }, [compareIdsKey, searchParams, setSearchParams])

  useEffect(() => {
    function syncStorage() {
      setCompareEntries(getCompareItems())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncStorage)
    return () => {
      window.removeEventListener(STORAGE_SYNC_EVENT, syncStorage)
    }
  }, [])

  useEffect(() => {
    if (!compareIdsKey) return undefined
    const ids = compareIdsKey.split(',').map(Number)
    const controller = new AbortController()
    fetchProductCompareData(ids, controller.signal)
      .then((res) => {
        if (controller.signal.aborted) return
        const missingSet = new Set(res.missingIds || [])
        const productById = new Map((res.products || []).map((product) => [product.id, product]))
        const currentEntries = compareEntriesRef.current
        const currentById = new Map(currentEntries.map((entry) => [entry.id, entry]))
        const nextEntries = ids
          .filter((id) => !missingSet.has(id))
          .map((id) => {
            const loaded = productById.get(id)
            const existing = currentById.get(id)
            return {
              id,
              name: loaded?.name || existing?.name || '',
              slug: loaded?.slug ?? existing?.slug ?? '',
            }
          })
        const nextKey = nextEntries.map((entry) => entry.id).join(',')
        const changed =
          missingSet.size > 0 ||
          nextEntries.length !== currentEntries.length ||
          nextEntries.some(
            (entry, index) =>
              entry.id !== currentEntries[index]?.id ||
              entry.name !== currentEntries[index]?.name ||
              entry.slug !== currentEntries[index]?.slug,
          )
        if (changed) {
          setCompareEntries(setCompareItems(nextEntries))
        }
        if (missingSet.size > 0) {
          toast.info('Một số sản phẩm không còn khả dụng đã được gỡ khỏi bảng so sánh.', {
            toastId: 'compare-pruned-missing',
          })
        }
        setCompareState({
          key: nextKey,
          retry,
          products: res.products,
          sameCategory: res.sameCategory,
          failed: false,
        })
      })
      .catch((error) => {
        if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
          return
        }
        setCompareState({
          key: compareIdsKey,
          retry,
          products: [],
          sameCategory: true,
          failed: true,
        })
      })
    return () => controller.abort()
  }, [compareIdsKey, retry])

  useEffect(() => {
    if (!pickerOpen) return undefined
    function handleKeyDown(event) {
      if (event.key === 'Escape') setPickerOpen(false)
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [pickerOpen])

  useEffect(() => {
    if (!pickerOpen) return undefined
    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      fetchCatalogFromApi({ ...getDefaultFilters(), q: pickerQuery.trim(), pageSize: 24 }, controller.signal)
        .then((res) => {
          if (controller.signal.aborted) return
          setPickerState({ query: pickerQuery, items: res.items || [], failed: false })
        })
        .catch((error) => {
          if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
            return
          }
          setPickerState({ query: pickerQuery, items: [], failed: true })
        })
    }, 180)
    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [pickerOpen, pickerQuery])

  const currentCompare = useMemo(() => {
    if (!compareIds.length) {
      return { products: [], sameCategory: true, failed: false }
    }
    return compareState?.key === compareIdsKey && compareState.retry === retry
      ? compareState
      : null
  }, [compareIds.length, compareIdsKey, compareState, retry])

  const products = useMemo(() => currentCompare?.products ?? [], [currentCompare])
  const sameCategory = currentCompare?.sameCategory ?? true
  const matrix = useMemo(() => getComparisonMatrix(products), [products])
  const selectedIds = useMemo(() => new Set(compareIds), [compareIds])

  const currentPicker = pickerState?.query === pickerQuery ? pickerState : null
  const pickerCandidates = useMemo(() => {
    const items = currentPicker?.items ?? []
    return items.filter((product) => !selectedIds.has(product.id))
  }, [currentPicker, selectedIds])

  const emptySlotCount = Math.max(0, MAX_COMPARE_ITEMS - products.length)
  const canFilterDiff = products.length >= 2
  const effectiveOnlyDiff = canFilterDiff && onlyDiff
  const totalVisibleSpecRows = useMemo(
    () =>
      matrix.reduce(
        (sum, group) =>
          sum +
          (effectiveOnlyDiff ? group.rows.filter((row) => row.isDifferent).length : group.rows.length),
        0,
      ),
    [effectiveOnlyDiff, matrix],
  )

  function handleRemoveProduct(product) {
    setCompareEntries(removeCompareItem(product.id))
    toast.info(`Đã bỏ “${product.name}” khỏi bảng so sánh`, { toastId: `compare-rm-${product.id}` })
  }

  function handleClearAll() {
    setCompareEntries(clearCompareItems())
    toast.info('Đã xóa toàn bộ danh sách so sánh', { toastId: 'compare-clear' })
  }

  function handlePickProduct(product) {
    const res = toggleCompareItem(product)
    setCompareEntries(res.items)
    if (res.limitReached) {
      toast.warn('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.', { toastId: 'compare-limit' })
      return
    }
    setPickerOpen(false)
    setPickerQuery('')
    toast.info(`Đã thêm “${product.name}” vào bảng so sánh`, { toastId: `compare-add-${product.id}` })
  }

  async function handleApplyPreset(preset) {
    presetAbortRef.current?.abort()
    const controller = new AbortController()
    presetAbortRef.current = controller
    try {
      const presetProducts = await fetchComparePresetProducts(preset, controller.signal)
      if (controller.signal.aborted) return
      if (!presetProducts.length) {
        toast.warn('Chưa tìm thấy sản phẩm phù hợp cho gợi ý so sánh.', { toastId: `preset-${preset.id}` })
        return
      }
      const entries = presetProducts.map((product) => ({
        id: product.id,
        name: product.name,
        slug: product.slug,
      }))
      setCompareEntries(setCompareItems(entries))
      toast.success(`Đã nạp nhanh: ${preset.title}`, { toastId: `preset-${preset.id}` })
    } catch (error) {
      if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
        return
      }
      toast.error('Không thể tải gợi ý so sánh lúc này.', { toastId: `preset-${preset.id}` })
    } finally {
      if (presetAbortRef.current === controller) presetAbortRef.current = null
    }
  }

  function handleAddToCart(product, variant) {
    outlet?.addToCart?.(product, variant, productImgRefs.current.get(product.id))
  }

  function resolveThumb(product) {
    return failedImages.has(product.id) ? PRODUCT_FALLBACK_SVG : product.thumbnailUrl || PRODUCT_FALLBACK_SVG
  }

  function markImageFailed(id) {
    setFailedImages((prev) => {
      if (prev.has(id)) return prev
      const next = new Set(prev)
      next.add(id)
      return next
    })
  }

  return (
    <div className="product-subpage">
      <div className="catalog-container">
        {outlet?.cartError && (
          <p className="detail-cart-error" role="alert">
            {outlet.cartError}
          </p>
        )}
        <nav aria-label="Breadcrumb" className="catalog-breadcrumb">
          <Link to="/">Trang chủ</Link>
          <ChevronRight size={14} />
          <Link to="/products">Sản phẩm</Link>
          <ChevronRight size={14} />
          <span aria-current="page">So sánh sản phẩm ({products.length}/{MAX_COMPARE_ITEMS})</span>
        </nav>

        <div className="subpage-header-row">
          <div>
            <h1>So sánh thông số kỹ thuật</h1>
            <p>
              Đặt cạnh nhau tối đa 4 thiết bị để đối chiếu cấu hình, giá bán và tự động đánh dấu
              thông số vượt trội nhất.
            </p>
          </div>

          {products.length > 0 && (
            <div className="compare-controls-bar">
              <label
                className={`compare-diff-toggle ${!canFilterDiff ? 'is-disabled' : ''}`}
                title={!canFilterDiff ? 'Chọn ít nhất 2 sản phẩm để lọc điểm khác biệt' : undefined}
              >
                <span>Chỉ hiện điểm khác biệt</span>
                <input
                  checked={effectiveOnlyDiff}
                  disabled={!canFilterDiff}
                  onChange={() => setOnlyDiff((prev) => !prev)}
                  type="checkbox"
                />
                <span aria-hidden="true" className={`stock-switch-track ${effectiveOnlyDiff ? 'is-on' : ''}`}>
                  <span className="stock-switch-thumb" />
                </span>
              </label>

              <button className="compare-clear-all-btn" onClick={handleClearAll} type="button">
                <Trash2 size={15} />
                <span>Xóa tất cả</span>
              </button>
            </div>
          )}
        </div>

        {!currentCompare ? (
          <div className="catalog-empty-state" role="status">
            <p>Đang tải dữ liệu so sánh sản phẩm…</p>
          </div>
        ) : currentCompare.failed ? (
          <div className="catalog-empty-state" role="alert">
            <h2>Không thể tải dữ liệu so sánh</h2>
            <p>Không thể kết nối máy chủ để đối chiếu sản phẩm lúc này.</p>
            <button
              className="catalog-empty-reset-btn"
              onClick={() => setRetry((prev) => prev + 1)}
              type="button"
            >
              <RotateCcw size={16} />
              <span>Thử lại</span>
            </button>
          </div>
        ) : products.length > 0 ? (
          <div className="compare-matrix-card">
            <TrueScaleComparator devices={products} />
            {!sameCategory && products.length >= 2 && (
              <div className="compare-category-note" role="note">
                Các sản phẩm thuộc danh mục khác nhau, một số tiêu chí kỹ thuật có thể không đồng nhất.
              </div>
            )}
            <div className="compare-scroll-wrap">
              <table className="compare-table">
                <thead>
                  <tr>
                    <th className="compare-lead-col" scope="col">
                      <span className="compare-lead-kicker">ĐANG SO SÁNH</span>
                      <h2>{products.length} thiết bị đã chọn</h2>
                      <p>Nhấn ⓘ cạnh từng tiêu chí để xem giải thích thông số kỹ thuật.</p>
                    </th>

                    {products.map((product) => {
                      const variants = product.variants || []
                      const variant =
                        variants.find((item) => item.stockQuantity > 0) || variants[0] || null
                      const pricing = getVariantPricing(variant)
                      const inStock = Boolean(variant && variant.stockQuantity > 0)
                      const inCartQty = variant
                        ? (outlet?.cartItems || []).reduce(
                            (sum, item) => sum + (item.variantId === variant.id ? item.quantity : 0),
                            0,
                          )
                        : 0
                      const atStockLimit = !inStock || inCartQty >= (variant?.stockQuantity ?? 0)
                      const variantPrice = variant ? pricing.effectivePrice : product.minPrice ?? 0
                      const comparePrice = variant ? pricing.comparePrice : null
                      return (
                        <th className="compare-product-col" key={product.id} scope="col">
                          <div className="compare-head-card">
                            <div className="compare-head-top">
                              <span className="compare-head-rating">
                                <Star fill="currentColor" size={13} />
                                {product.rating} ({product.reviewCount})
                              </span>
                              <button
                                aria-label={`Bỏ ${product.name}`}
                                className="compare-remove-btn"
                                onClick={() => handleRemoveProduct(product)}
                                type="button"
                              >
                                <X size={13} /> Bỏ
                              </button>
                            </div>

                            <Link
                              className="compare-thumb-link"
                              to={`/products/${product.slug}${variant?.id ? `?variant=${variant.id}` : ''}`}
                            >
                              <img
                                alt={product.name}
                                onError={() => markImageFailed(product.id)}
                                ref={(node) => {
                                  if (node) productImgRefs.current.set(product.id, node)
                                  else productImgRefs.current.delete(product.id)
                                }}
                                src={resolveThumb(product)}
                              />
                            </Link>

                            <Link
                              className="compare-name-link"
                              to={`/products/${product.slug}${variant?.id ? `?variant=${variant.id}` : ''}`}
                            >
                              {product.name}
                            </Link>
                            <span className="compare-variant-sub">{variant?.name || product.brandName}</span>

                            <div className="compare-head-price">
                              <strong className={pricing.isFlashSale ? 'is-flash-sale' : undefined}>
                                {formatVnd(variantPrice)}
                              </strong>
                              {comparePrice && comparePrice > variantPrice && (
                                <del>{formatVnd(comparePrice)}</del>
                              )}
                              {pricing.isFlashSale && (
                                <span className="badge-flash-sale">
                                  <Zap size={10} fill="currentColor" aria-hidden="true" /> Flash Sale
                                </span>
                              )}
                            </div>

                            <button
                              className="compare-add-btn"
                              data-cart-anchor="true"
                              data-variant-id={variant?.id}
                              disabled={atStockLimit || Boolean(outlet?.cartBusy)}
                              onClick={() => variant && handleAddToCart(product, variant)}
                              title={inStock && atStockLimit ? 'Đã đủ tồn kho trong giỏ hàng' : undefined}
                              type="button"
                            >
                              <ShoppingCart size={14} />
                              <span>{!inStock ? 'Hết hàng' : atStockLimit ? 'Đã đủ trong giỏ' : 'Thêm vào giỏ'}</span>
                            </button>
                          </div>
                        </th>
                      )
                    })}

                    {Array.from({ length: emptySlotCount }, (_, idx) => (
                      <th className="compare-product-col" key={`empty-${idx}`} scope="col">
                        <button
                          className="compare-add-slot-btn"
                          onClick={() => setPickerOpen(true)}
                          type="button"
                        >
                          <span className="compare-plus-circle">
                            <Plus size={20} />
                          </span>
                          <strong>Thêm sản phẩm</strong>
                          <small>Chọn thêm thiết bị để đối chiếu</small>
                        </button>
                      </th>
                    ))}
                  </tr>
                </thead>

                <tbody>
                  {totalVisibleSpecRows === 0 ? (
                    <tr>
                      <td className="compare-no-diff-cell" colSpan={1 + MAX_COMPARE_ITEMS}>
                        Các sản phẩm đang chọn có thông số giống nhau ở toàn bộ tiêu chí. Tắt chế độ
                        “Chỉ hiện điểm khác biệt” để xem đầy đủ bảng thông số.
                      </td>
                    </tr>
                  ) : (
                    matrix.map((group) => {
                      const visibleRows = effectiveOnlyDiff
                        ? group.rows.filter((row) => row.isDifferent)
                        : group.rows
                      if (visibleRows.length === 0) return null

                      return (
                        <Fragment key={group.title}>
                          <tr className="compare-group-row">
                            <th colSpan={1 + MAX_COMPARE_ITEMS} scope="colgroup">
                              {group.title}
                            </th>
                          </tr>
                          {visibleRows.map((row) => (
                              <tr
                                className={`compare-spec-row ${row.isDifferent ? 'is-diff' : ''}`}
                                key={row.key}
                              >
                                <th className="compare-row-label" scope="row">
                                  <div className="compare-label-inner">
                                    <span>{row.label}</span>
                                    {row.tooltip && (
                                      <SpecTooltip
                                        label={row.label}
                                        placement="right"
                                        size={13}
                                        text={row.tooltip}
                                      />
                                    )}
                                  </div>
                                </th>

                                {products.map((product, colIndex) => {
                                  const isBest = row.bestProductIds.includes(product.id)
                                  return (
                                    <td
                                      className={isBest ? 'compare-cell-best' : ''}
                                      key={`${row.key}-${product.id}`}
                                    >
                                      <div className="compare-cell-content">
                                        <span>{row.cells[colIndex]}</span>
                                        {isBest && <span className="compare-best-badge">Tốt nhất</span>}
                                      </div>
                                    </td>
                                  )
                                })}

                                {Array.from({ length: emptySlotCount }, (_, idx) => (
                                  <td className="compare-cell-empty" key={`${row.key}-empty-${idx}`}>
                                    —
                                  </td>
                                ))}
                              </tr>
                            ))}
                        </Fragment>
                      )
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>
        ) : (
          <div className="compare-empty-state">
            <div className="catalog-empty-icon">
              <ArrowLeftRight size={32} />
            </div>
            <h2>Chưa có sản phẩm nào trong bảng so sánh</h2>
            <p>
              Hãy bấm biểu tượng so sánh trên từng sản phẩm hoặc chọn nhanh một gợi ý so sánh phổ
              biến bên dưới.
            </p>

            <div className="compare-preset-grid">
              {COMPARE_PRESETS.map((preset) => (
                <button
                  className="compare-preset-card"
                  key={preset.id}
                  onClick={() => handleApplyPreset(preset)}
                  type="button"
                >
                  <Sparkles size={16} />
                  <div>
                    <strong>{preset.title}</strong>
                    <span>{preset.subtitle}</span>
                  </div>
                </button>
              ))}
            </div>

            <div className="compare-empty-actions">
              <button className="catalog-empty-reset-btn" onClick={() => setPickerOpen(true)} type="button">
                <Plus size={16} />
                <span>Chọn sản phẩm thủ công</span>
              </button>
              <Link className="compare-browse-link" to="/products">
                Xem danh mục sản phẩm
              </Link>
            </div>
          </div>
        )}
      </div>

      {pickerOpen && (
        <div
          aria-label="Chọn sản phẩm để so sánh"
          aria-modal="true"
          className="detail-lightbox-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setPickerOpen(false)
          }}
          role="dialog"
          ref={pickerRef}
          tabIndex={-1}
        >
          <div className="compare-picker-modal">
            <div className="compare-picker-head">
              <div>
                <h2>Thêm sản phẩm vào bảng so sánh</h2>
                <p>Đã chọn {products.length}/{MAX_COMPARE_ITEMS} thiết bị</p>
              </div>
              <button
                aria-label="Đóng hộp chọn sản phẩm"
                className="filter-drawer-close"
                onClick={() => setPickerOpen(false)}
                type="button"
              >
                <X size={18} />
              </button>
            </div>

            <div className="compare-picker-search">
              <Search size={16} />
              <input
                aria-label="Tìm sản phẩm để so sánh"
                autoFocus
                onChange={(event) => setPickerQuery(event.target.value)}
                placeholder="Nhập tên máy, hãng hoặc danh mục..."
                value={pickerQuery}
              />
            </div>

            <div className="compare-picker-list">
              {!currentPicker ? (
                <p className="compare-picker-empty" role="status">Đang tải danh sách sản phẩm…</p>
              ) : currentPicker.failed ? (
                <p className="compare-picker-empty" role="alert">Không thể tải danh sách sản phẩm từ máy chủ. Vui lòng thử lại.</p>
              ) : pickerCandidates.length === 0 ? (
                <p className="compare-picker-empty">Không còn sản phẩm phù hợp để thêm.</p>
              ) : (
                pickerCandidates.map((product) => {
                  const variant = product.defaultVariant || product.variants?.[0]
                  const pickerPricing = getVariantPricing(variant)
                  const pickerPrice = variant ? pickerPricing.effectivePrice : product.minPrice ?? 0
                  return (
                    <button
                      className="compare-picker-item"
                      key={product.id}
                      onClick={() => handlePickProduct(product)}
                      type="button"
                    >
                      <img
                        alt={product.name}
                        onError={() => markImageFailed(product.id)}
                        src={resolveThumb(product) || PRODUCT_FALLBACK_SVG}
                      />
                      <div className="compare-picker-info">
                        <strong>{product.name}</strong>
                        <span>
                          {product.brandName} · {product.categoryName}
                        </span>
                      </div>
                      <span className={`compare-picker-price ${pickerPricing.isFlashSale ? 'is-flash-sale' : ''}`}>
                        {formatVnd(pickerPrice)}
                      </span>
                    </button>
                  )
                })
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}

export default ComparePage
