import { useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowLeftRight,
  ArrowRight,
  ChevronRight,
  Heart,
  ShoppingCart,
  Trash2,
} from 'lucide-react'
import { Link, useNavigate, useOutletContext } from 'react-router-dom'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import { enrichWishlistItems } from '../services/productDetailService'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'
import {
  clearCompareItems,
  clearWishlistItems,
  getCompareItems,
  getWishlistItems,
  removeCompareItem,
  removeWishlistItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
} from '../utils/productStorage'
import '../styles/catalog.css'
import '../styles/productPages.css'

function WishlistPage() {
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const [wishlistEntries, setWishlistEntries] = useState(() => getWishlistItems())
  const [compareEntries, setCompareEntries] = useState(() => getCompareItems())
  const [filterMode, setFilterMode] = useState('all')
  const [sortBy, setSortBy] = useState('newest')
  const [failedImages, setFailedImages] = useState(() => new Set())
  const [toastMessage, setToastMessage] = useState('')
  const toastTimerRef = useRef(null)

  useEffect(() => {
    function syncStorage() {
      setWishlistEntries(getWishlistItems())
      setCompareEntries(getCompareItems())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncStorage)
    return () => {
      window.removeEventListener(STORAGE_SYNC_EVENT, syncStorage)
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current)
    }
  }, [])

  function showToast(message) {
    setToastMessage(message)
    if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current)
    toastTimerRef.current = window.setTimeout(() => setToastMessage(''), 2400)
  }

  const allItems = useMemo(() => enrichWishlistItems(wishlistEntries), [wishlistEntries])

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
        return copy.sort((a, b) => a.defaultVariant.price - b.defaultVariant.price)
      case 'price-desc':
        return copy.sort((a, b) => b.defaultVariant.price - a.defaultVariant.price)
      case 'discount':
        return copy.sort((a, b) => b.promoDiscount - a.promoDiscount)
      case 'newest':
      default:
        return copy
    }
  }, [allItems, filterMode, sortBy])

  const compareIds = useMemo(() => new Set(compareEntries.map((item) => item.id)), [compareEntries])

  function handleRemoveWishlist(product) {
    setWishlistEntries(removeWishlistItem(product.id))
    showToast(`Đã xóa “${product.name}” khỏi yêu thích`)
  }

  function handleClearWishlist() {
    setWishlistEntries(clearWishlistItems())
    showToast('Đã xóa toàn bộ danh sách yêu thích')
  }

  function handleAddToCart(product) {
    if (!product.hasStock) return
    outlet?.addToCart?.()
    showToast(`Đã thêm ${product.name} (${product.defaultVariant.name}) vào giỏ hàng`)
  }

  function handleAddAllToCart() {
    const inStockItems = visibleItems.filter((item) => item.hasStock)
    if (!inStockItems.length) {
      showToast('Không có sản phẩm còn hàng trong mục đang xem.')
      return
    }
    inStockItems.forEach(() => outlet?.addToCart?.())
    showToast(`Đã thêm ${inStockItems.length} sản phẩm còn hàng vào giỏ`)
  }

  function handleToggleCompare(product) {
    const res = toggleCompareItem(product)
    setCompareEntries(res.items)
    if (res.limitReached) {
      showToast('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.')
      return
    }
    showToast(
      res.added
        ? `Đã thêm “${product.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${product.name}” khỏi so sánh`,
    )
  }

  return (
    <div className="product-subpage">
      <div className="catalog-container">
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

              <button className="compare-clear-all-btn" onClick={handleClearWishlist} type="button">
                <Trash2 size={15} />
                <span>Xóa hết</span>
              </button>
            </div>
          )}
        </div>

        {allItems.length === 0 ? (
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
              const discount = calcDiscountPercent(variant.price, variant.originalPrice)
              const compared = compareIds.has(item.id)
              const imgUrl = failedImages.has(item.id) ? PRODUCT_FALLBACK_SVG : item.thumbnailUrl

              return (
                <article className="wishlist-card" key={item.id}>
                  <div className="wishlist-card-stage">
                    <div className="wishlist-stage-top">
                      {item.priceDropFromSaved > 0 ? (
                        <span className="wishlist-alert-pill is-drop">
                          ↓ Giảm {formatVnd(item.priceDropFromSaved)} từ lúc lưu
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
                        type="button"
                      >
                        <Trash2 size={14} />
                      </button>
                    </div>

                    <Link className="wishlist-img-link" to={`/products/${item.slug}`}>
                      <img
                        alt={item.name}
                        loading="lazy"
                        onError={() =>
                          setFailedImages((prev) => new Set(prev).add(item.id))
                        }
                        src={imgUrl}
                      />
                    </Link>
                  </div>

                  <div className="wishlist-card-body">
                    <Link className="wishlist-title-link" to={`/products/${item.slug}`}>
                      {item.name}
                    </Link>
                    <span className="wishlist-variant-text">
                      {variant.name} · {item.brandName}
                    </span>

                    <div className="wishlist-price-row">
                      <strong>{formatVnd(variant.price)}</strong>
                      {variant.originalPrice && variant.originalPrice > variant.price && (
                        <del>{formatVnd(variant.originalPrice)}</del>
                      )}
                      {discount && <span className="badge-discount">-{discount}%</span>}
                    </div>

                    <div className="wishlist-card-actions">
                      <button
                        className="wishlist-cart-btn"
                        data-cart-anchor="true"
                        data-variant-id={variant.id}
                        disabled={!item.hasStock}
                        onClick={() => handleAddToCart(item)}
                        type="button"
                      >
                        <ShoppingCart size={15} />
                        <span>{item.hasStock ? 'Thêm vào giỏ' : 'Hết hàng'}</span>
                      </button>

                      <button
                        aria-label={compared ? `Bỏ so sánh ${item.name}` : `So sánh ${item.name}`}
                        aria-pressed={compared}
                        className={`wishlist-compare-btn ${compared ? 'is-active' : ''}`}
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

      {toastMessage && (
        <div aria-live="polite" className="catalog-toast" role="status">
          {toastMessage}
        </div>
      )}
    </div>
  )
}

export default WishlistPage
