import { useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowLeftRight,
  ArrowRight,
  ChevronRight,
  Heart,
  RotateCcw,
  ShoppingCart,
  Trash2,
  Zap,
} from 'lucide-react'
import { Link, useNavigate, useOutletContext } from 'react-router-dom'
import { toast } from 'react-toastify'
import { useAccessToken } from '../api/client'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import { fetchWishlistProducts } from '../services/productDetailService'
import { getVariantPricing } from '../utils/flashSale'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'
import {
  clearCompareItems,
  getCompareItems,
  removeCompareItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
} from '../utils/productStorage'
import '../styles/catalog.css'
import '../styles/productPages.css'

function WishlistContent() {
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const wishlist = outlet.wishlist
  const wishlistEntries = wishlist.entries
  const [compareEntries, setCompareEntries] = useState(() => getCompareItems())
  const [wishlistState, setWishlistState] = useState(null)
  const [retry, setRetry] = useState(0)
  const [filterMode, setFilterMode] = useState('all')
  const [sortBy, setSortBy] = useState('newest')
  const [failedImages, setFailedImages] = useState(() => new Set())
  const itemImgRefs = useRef(new Map())
  const products = useRef({ retry: 0, cache: new Map() })

  const wishlistKey = useMemo(
    () => wishlistEntries.map((entry) => `${entry.id}:${entry.savedPrice ?? ''}`).join(','),
    [wishlistEntries],
  )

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
    if (products.current.retry !== retry) products.current = { retry, cache: new Map() }
    const cache = products.current.cache
    const retainedIds = new Set(wishlistEntries.map(({ id }) => id))
    for (const id of cache.keys()) {
      if (!retainedIds.has(id)) cache.delete(id)
    }
    if (!wishlistEntries.length) return undefined
    const controller = new AbortController()
    fetchWishlistProducts(wishlistEntries, controller.signal, cache)
      .then((res) => {
        if (controller.signal.aborted) return
        setWishlistState({
          key: wishlistKey,
          retry,
          items: res.items,
          failedCount: res.failedCount ?? 0,
          notFoundCount: res.notFoundCount ?? 0,
          failed: false,
        })
      })
      .catch((error) => {
        if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
          return
        }
        setWishlistState({
          key: wishlistKey,
          retry,
          items: [],
          failedCount: 0,
          notFoundCount: 0,
          failed: true,
        })
      })
    return () => controller.abort()
  }, [wishlistEntries, wishlistKey, retry])

  const currentWishlist = useMemo(() => {
    if (!wishlistEntries.length) return { items: [], failedCount: 0, notFoundCount: 0, failed: false }
    return wishlistState?.key === wishlistKey && wishlistState.retry === retry
      ? wishlistState
      : null
  }, [wishlistEntries.length, wishlistKey, wishlistState, retry])

  const allItems = useMemo(() => currentWishlist?.items ?? [], [currentWishlist])

  const counts = useMemo(
    () => ({
      all: allItems.length,
      discounted: allItems.filter((item) => item.priceDropFromSaved > 0 || item.promoDiscount > 0)
        .length,
      inStock: allItems.filter((item) => item.hasStock).length,
    }),
    [allItems],
  )

  const visibleItems = useMemo(() => {
    const filtered = allItems.filter((item) => {
      if (filterMode === 'discounted') {
        return item.priceDropFromSaved > 0 || item.promoDiscount > 0
      }
      if (filterMode === 'inStock') {
        return item.hasStock
      }
      return true
    })

    const copy = [...filtered]
    switch (sortBy) {
      case 'price-asc':
        return copy.sort(
          (a, b) =>
            (a.defaultVariant?.price ?? a.minPrice ?? 0) -
            (b.defaultVariant?.price ?? b.minPrice ?? 0),
        )
      case 'price-desc':
        return copy.sort(
          (a, b) =>
            (b.defaultVariant?.price ?? b.minPrice ?? 0) -
            (a.defaultVariant?.price ?? a.minPrice ?? 0),
        )
      case 'discount':
        return copy.sort(
          (a, b) =>
            Math.max(b.promoDiscount, b.priceDropFromSaved) -
            Math.max(a.promoDiscount, a.priceDropFromSaved),
        )
      case 'newest':
      default:
        return copy
    }
  }, [allItems, filterMode, sortBy])

  const compareIds = useMemo(() => new Set(compareEntries.map((item) => item.id)), [compareEntries])

  async function handleRemoveWishlist(product) {
    if (!await wishlist.remove(product.id)) return
    toast.info(`Đã xóa “${product.name}” khỏi yêu thích`, { toastId: `wishlist-rm-${product.id}` })
  }

  async function handleClearWishlist() {
    if (!await wishlist.clear()) return
    toast.info('Đã xóa toàn bộ danh sách yêu thích', { toastId: 'wishlist-clear' })
  }

  function handleAddToCart(product) {
    if (!product.hasStock) return
    outlet?.addToCart?.(product, product.defaultVariant, itemImgRefs.current.get(product.id))
  }

  function handleAddAllToCart() {
    const inStockItems = visibleItems.filter((item) => item.hasStock)
    if (!inStockItems.length) {
      toast.warn('Không có sản phẩm còn hàng trong mục đang xem.', { toastId: 'wishlist-empty-stock' })
      return
    }
    outlet?.addManyToCart?.(
      inStockItems.map((item) => ({
        product: item,
        variant: item.defaultVariant,
        quantity: 1,
      })),
    )
  }

  function handleToggleCompare(product) {
    const res = toggleCompareItem(product)
    setCompareEntries(res.items)
    if (res.limitReached) {
      toast.warn('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.', { toastId: 'compare-limit' })
      return
    }
    toast.info(
      res.added
        ? `Đã thêm “${product.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${product.name}” khỏi so sánh`,
      { toastId: `compare-${product.id}` },
    )
  }

  return (
    <div className="product-subpage">
      {!wishlist.signedIn && <p className="catalog-container"><Link to="/login">Đăng nhập để xem danh sách yêu thích</Link></p>}
      {wishlist.loading && <p className="catalog-container" role="status">Đang tải danh sách yêu thích…</p>}
      {wishlist.forbidden && <p className="catalog-container">Danh sách yêu thích dành cho tài khoản khách hàng.</p>}
      {wishlist.failed && <div className="catalog-container" role="alert">Không thể tải danh sách yêu thích. <button type="button" className="btn btn-link" onClick={wishlist.reload}>Thử lại</button></div>}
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
          <span aria-current="page">Yêu thích ({allItems.length})</span>
        </nav>

        <div className="subpage-header-row">
          <div>
            <h1>Danh sách yêu thích ({allItems.length} sản phẩm)</h1>
            <p>
              Theo dõi biến động giá tự động · Chuyển nhanh sang So sánh hoặc Thêm vào giỏ hàng.
            </p>
          </div>

          {allItems.length > 0 && (
            <div className="wishlist-toolbar-actions">
              <div className="wishlist-filter-tabs" role="tablist">
                {[
                  { id: 'all', label: `Tất cả (${counts.all})` },
                  { id: 'discounted', label: `Đang giảm (${counts.discounted})` },
                  { id: 'inStock', label: `Còn hàng (${counts.inStock})` },
                ].map((tab) => (
                  <button
                    aria-selected={filterMode === tab.id}
                    className={`wishlist-tab-btn ${filterMode === tab.id ? 'is-active' : ''}`}
                    key={tab.id}
                    onClick={() => setFilterMode(tab.id)}
                    role="tab"
                    type="button"
                  >
                    {tab.label}
                  </button>
                ))}
              </div>

              <select
                aria-label="Sắp xếp sản phẩm yêu thích"
                className="wishlist-sort-select"
                onChange={(event) => setSortBy(event.target.value)}
                value={sortBy}
              >
                <option value="newest">Mới lưu gần đây</option>
                <option value="price-asc">Giá thấp → cao</option>
                <option value="price-desc">Giá cao → thấp</option>
                <option value="discount">Giảm giá nhiều</option>
              </select>

              <button className="wishlist-add-all-btn" onClick={handleAddAllToCart} type="button">
                <ShoppingCart size={15} />
                <span>Thêm tất cả vào giỏ</span>
              </button>

              <button className="compare-clear-all-btn" disabled={wishlist.busy} onClick={handleClearWishlist} type="button">
                <Trash2 size={15} />
                <span>Xóa hết</span>
              </button>
            </div>
          )}
        </div>

        {currentWishlist && (currentWishlist.failedCount > 0 || currentWishlist.notFoundCount > 0) && (
          <div className="wishlist-sync-banner" role="alert">
            <span>
              {currentWishlist.failedCount > 0
                ? `Không thể cập nhật thông tin mới nhất cho ${currentWishlist.failedCount} sản phẩm do lỗi kết nối (đang giữ bản đã lưu tạm).`
                : `Có ${currentWishlist.notFoundCount} sản phẩm đã ngừng kinh doanh hoặc không còn trên máy chủ.`}
            </span>
            {currentWishlist.failedCount > 0 && (
              <button
                className="wishlist-sync-retry"
                onClick={() => setRetry((prev) => prev + 1)}
                type="button"
              >
                <RotateCcw size={13} />
                <span>Thử lại</span>
              </button>
            )}
          </div>
        )}

        {(!wishlist.signedIn || wishlist.loading || wishlist.failed || wishlist.forbidden) ? null : !currentWishlist ? (
          <div className="wishlist-empty-state" role="status">
            <p>Đang tải danh sách yêu thích…</p>
          </div>
        ) : currentWishlist.failed ? (
          <div className="catalog-empty-state" role="alert">
            <h2>Không thể tải danh sách yêu thích</h2>
            <p>Không thể đồng bộ thông tin sản phẩm từ máy chủ lúc này.</p>
            <button
              className="catalog-empty-reset-btn"
              onClick={() => setRetry((prev) => prev + 1)}
              type="button"
            >
              <RotateCcw size={16} />
              <span>Thử lại</span>
            </button>
          </div>
        ) : allItems.length === 0 ? (
          <div className="wishlist-empty-state">
            <div className="wishlist-empty-heart">
              <Heart size={32} />
            </div>
            <h2>Danh sách yêu thích chưa có sản phẩm</h2>
            <p>
              Hãy nhấn biểu tượng trái tim ♥ ở bất kỳ sản phẩm nào để lưu lại theo dõi giá và đối
              chiếu thông số sau này.
            </p>
            <Link className="catalog-empty-reset-btn" style={{ textDecoration: 'none' }} to="/products">
              <span>Khám phá sản phẩm ngay</span>
              <ArrowRight size={16} />
            </Link>
          </div>
        ) : visibleItems.length === 0 ? (
          <div className="catalog-empty-state">
            <h2>Không có sản phẩm nào khớp bộ lọc hiện tại</h2>
            <p>Thử chuyển về tab Tất cả để xem toàn bộ sản phẩm đã lưu.</p>
            <button
              className="catalog-empty-reset-btn"
              onClick={() => setFilterMode('all')}
              type="button"
            >
              Xem tất cả ({allItems.length})
            </button>
          </div>
        ) : (
          <div className="wishlist-grid">
            {visibleItems.map((item) => {
              const variant = item.defaultVariant
              const pricing = getVariantPricing(variant)
              const variantPrice = variant ? pricing.effectivePrice : item.minPrice ?? 0
              const comparePrice = variant ? pricing.comparePrice : item.comparePrice
              const discount = pricing.discountPercent || calcDiscountPercent(variantPrice, comparePrice)
              const compared = compareIds.has(item.id)
              const imgUrl = failedImages.has(item.id) ? PRODUCT_FALLBACK_SVG : item.thumbnailUrl

              return (
                <article className="wishlist-card" key={item.id}>
                  <div className="wishlist-card-stage">
                    <div className="wishlist-stage-top">
                      {item.loadFailed ? (
                        <span className="wishlist-alert-pill is-out">
                          {item.unavailableReason === 'not-found'
                            ? '● Ngừng kinh doanh'
                            : '● Tạm lỗi kết nối'}
                        </span>
                      ) : pricing.isFlashSale ? (
                        <span className="wishlist-alert-pill is-drop">
                          <Zap size={12} fill="currentColor" aria-hidden="true" /> Flash Sale{discount ? ` -${discount}%` : ''}
                        </span>
                      ) : item.promoDiscount > 0 ? (
                        <span className="wishlist-alert-pill is-drop">
                          ↓ Tiết kiệm {formatVnd(item.promoDiscount)}
                        </span>
                      ) : (
                        <span
                          className={`wishlist-alert-pill ${item.hasStock ? 'is-stock' : 'is-out'}`}
                        >
                          {item.hasStock ? '● Còn hàng · Giao nhanh 2h' : '● Tạm hết hàng'}
                        </span>
                      )}

                      <button
                        aria-label={`Xóa ${item.name} khỏi yêu thích`}
                        className="wishlist-remove-icon-btn"
                        onClick={() => handleRemoveWishlist(item)}
                        disabled={wishlist.busy}
                        type="button"
                      >
                        <Trash2 size={14} />
                      </button>
                    </div>

                    {item.slug ? (
                      <Link
                        className="wishlist-img-link"
                        to={`/products/${item.slug}${variant?.id ? `?variant=${variant.id}` : ''}`}
                      >
                        <img
                          alt={item.name}
                          loading="lazy"
                          onError={() =>
                            setFailedImages((prev) => new Set(prev).add(item.id))
                          }
                          ref={(node) => {
                            if (node) itemImgRefs.current.set(item.id, node)
                            else itemImgRefs.current.delete(item.id)
                          }}
                          src={imgUrl || PRODUCT_FALLBACK_SVG}
                        />
                      </Link>
                    ) : (
                      <span className="wishlist-img-link">
                        <img alt={item.name} loading="lazy" src={PRODUCT_FALLBACK_SVG} />
                      </span>
                    )}
                  </div>

                  <div className="wishlist-card-body">
                    {item.slug ? (
                      <Link
                        className="wishlist-title-link"
                        to={`/products/${item.slug}${variant?.id ? `?variant=${variant.id}` : ''}`}
                      >
                        {item.name}
                      </Link>
                    ) : (
                      <span className="wishlist-title-link">{item.name}</span>
                    )}
                    <span className="wishlist-variant-text">
                      {variant?.name ? `${variant.name} · ` : ''}
                      {item.brandName}
                    </span>

                    <div className="wishlist-price-row">
                      <strong className={pricing.isFlashSale ? 'is-flash-sale' : undefined}>
                        {variantPrice > 0 ? formatVnd(variantPrice) : 'Đang cập nhật'}
                      </strong>
                      {comparePrice && comparePrice > variantPrice && (
                        <del>{formatVnd(comparePrice)}</del>
                      )}
                      {discount && <span className="badge-discount">-{discount}%</span>}
                    </div>

                    <div className="wishlist-card-actions">
                      <button
                        className="wishlist-cart-btn"
                        data-cart-anchor="true"
                        data-variant-id={variant?.id}
                        disabled={item.loadFailed || !item.hasStock || !variant}
                        onClick={() => handleAddToCart(item)}
                        type="button"
                      >
                        <ShoppingCart size={15} />
                        <span>
                          {item.loadFailed
                            ? 'Chưa thể đồng bộ'
                            : item.hasStock
                              ? 'Thêm vào giỏ'
                              : 'Hết hàng'}
                        </span>
                      </button>

                      <button
                        aria-label={compared ? `Bỏ so sánh ${item.name}` : `So sánh ${item.name}`}
                        aria-pressed={compared}
                        className={`wishlist-compare-btn ${compared ? 'is-active' : ''}`}
                        disabled={item.loadFailed}
                        onClick={() => handleToggleCompare(item)}
                        title={compared ? 'Đang so sánh' : 'Thêm vào so sánh'}
                        type="button"
                      >
                        <ArrowLeftRight size={15} />
                      </button>
                    </div>
                  </div>
                </article>
              )
            })}
          </div>
        )}
      </div>

      <CompareFloatingDock
        items={compareEntries}
        onClear={() => setCompareEntries(clearCompareItems())}
        onCompareNow={() => navigate('/compare')}
        onRemove={(id) => setCompareEntries(removeCompareItem(id))}
      />
    </div>
  )
}

export default function WishlistPage() {
  const token = useAccessToken()
  return <WishlistContent key={token} />
}
