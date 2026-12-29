import { useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowLeftRight,
  ArrowUpRight,
  Check,
  Heart,
  Minus,
  Plus,
  ShoppingCart,
  Star,
  X,
  Zap,
} from 'lucide-react'
import { Link } from 'react-router-dom'
import { buildProductGallery } from '../../services/productDetailService'
import { getVariantPricing } from '../../utils/flashSale'
import { formatVnd } from '../../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import { extractQuickSpecs, resolveColorSwatchHex } from '../../utils/productSpecs'
import '../../styles/flashSale.css'

function ProductQuickViewModal({
  cartBusy = false,
  cartItems = [],
  isCompared,
  isWishlisted,
  onAddToCart,
  onClose,
  onToggleCompare,
  onToggleWishlist,
  product,
  wishlistBusy = false,
}) {
  const [selectedVariantId, setSelectedVariantId] = useState(
    () =>
      product.defaultVariant?.id ??
      product.variants.find((v) => v.stockQuantity > 0)?.id ??
      product.variants[0]?.id,
  )
  const [activeImageIdx, setActiveImageIdx] = useState(0)
  const [quantity, setQuantity] = useState(1)
  const [justAdded, setJustAdded] = useState(false)
  const [isAdding, setIsAdding] = useState(false)
  const [failedUrls, setFailedUrls] = useState(() => new Set())
  const mainImgRef = useRef(null)
  const addedTimerRef = useRef(null)
  const addingRef = useRef(false)

  const gallery = useMemo(() => buildProductGallery(product), [product])

  useEffect(() => {
    function handleKeyDown(event) {
      if (event.key === 'Escape') onClose()
    }
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    window.addEventListener('keydown', handleKeyDown)
    return () => {
      document.body.style.overflow = previousOverflow
      window.removeEventListener('keydown', handleKeyDown)
      if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
    }
  }, [onClose])

  const activeVariant =
    product.variants.find((v) => v.id === selectedVariantId) || product.variants[0]
  const inStock = (activeVariant?.stockQuantity ?? 0) > 0
  const inCartQty = activeVariant
    ? cartItems.reduce((sum, item) => sum + (item.variantId === activeVariant.id ? item.quantity : 0), 0)
    : 0
  const remainingStock = Math.max(0, (activeVariant?.stockQuantity ?? 0) - inCartQty)
  const atStockLimit = !inStock || remainingStock === 0
  const maxQty = Math.max(1, remainingStock)
  const safeQty = Math.min(quantity, maxQty)
  const pricing = getVariantPricing(activeVariant)
  const discount = pricing.discountPercent
  const displayPrice = activeVariant ? pricing.effectivePrice : product.minPrice
  const comparePrice = activeVariant ? pricing.comparePrice : null

  const currentImage = gallery[Math.min(activeImageIdx, gallery.length - 1)] || {
    id: 'fallback',
    url: PRODUCT_FALLBACK_SVG,
    caption: product.name,
  }

  function resolveUrl(url) {
    return failedUrls.has(url) ? PRODUCT_FALLBACK_SVG : url
  }

  async function handleAddClick() {
    if (atStockLimit || !activeVariant || addingRef.current || cartBusy) return
    addingRef.current = true
    setIsAdding(true)
    try {
      const added = await onAddToCart(product, activeVariant, mainImgRef.current, safeQty)
      if (!added) return
      setJustAdded(true)
      if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
      addedTimerRef.current = window.setTimeout(() => setJustAdded(false), 1400)
    } finally {
      addingRef.current = false
      setIsAdding(false)
    }
  }

  const quickSpecs = extractQuickSpecs(product)

  const detailUrl = activeVariant
    ? `/products/${product.slug}?variant=${activeVariant.id}`
    : `/products/${product.slug}`

  return (
    <div
      aria-label={`Xem nhanh ${product.name}`}
      aria-modal="true"
      className="detail-lightbox-backdrop quick-view-backdrop"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose()
      }}
      role="dialog"
    >
      <div className="quick-view-modal">
        <button
          aria-label="Đóng xem nhanh"
          className="quick-view-close"
          onClick={onClose}
          type="button"
        >
          <X size={19} />
        </button>

        <div className="quick-view-grid">
          <div className="quick-view-media">
            <div className="quick-view-stage">
              <div className="catalog-card-badges">
                {pricing.isFlashSale && (
                  <span className="badge-flash-sale">
                    <Zap size={11} fill="currentColor" aria-hidden="true" /> Flash Sale
                  </span>
                )}
                {discount && <span className="badge-discount">-{discount}%</span>}
                {product.badge && <span className="badge-promo">{product.badge}</span>}
              </div>
              <img
                alt={activeVariant ? `${product.name} - ${activeVariant.name}` : product.name}
                onError={() => setFailedUrls((prev) => new Set(prev).add(currentImage.url))}
                ref={mainImgRef}
                src={resolveUrl(currentImage.url)}
              />
            </div>

            {gallery.length > 1 && (
              <div className="quick-view-thumbs">
                {gallery.slice(0, 4).map((item, idx) => (
                  <button
                    aria-label={`Ảnh ${idx + 1}`}
                    className={`quick-view-thumb-btn ${idx === activeImageIdx ? 'is-active' : ''}`}
                    key={item.id}
                    onClick={() => setActiveImageIdx(idx)}
                    type="button"
                  >
                    <img
                      alt={item.caption}
                      onError={() => setFailedUrls((prev) => new Set(prev).add(item.url))}
                      src={resolveUrl(item.url)}
                    />
                  </button>
                ))}
              </div>
            )}
          </div>

          <div className="quick-view-body">
            <div className="quick-view-meta">
              <span>
                {product.brandName.toUpperCase()} · {product.categoryName}
                {activeVariant?.sku ? ` · SKU: ${activeVariant.sku}` : ''}
              </span>
              <span className="catalog-card-rating">
                <Star fill="currentColor" size={13} />
                <strong>{product.rating}</strong>
                <span>({product.reviewCount})</span>
              </span>
            </div>

            <h2 className="quick-view-title">{product.name}</h2>
            <p className="quick-view-desc">{product.shortDescription}</p>

            <div className="quick-view-price-box">
              <strong className={pricing.isFlashSale ? 'is-flash-sale' : ''}>{formatVnd(displayPrice)}</strong>
              {comparePrice && comparePrice > displayPrice && (
                <del>{formatVnd(comparePrice)}</del>
              )}
              <span className={`detail-stock-pill ${inStock ? 'in-stock' : 'out-stock'}`}>
                {inStock ? `● Còn ${activeVariant.stockQuantity} máy` : '● Tạm hết hàng'}
              </span>
            </div>

            {product.variants.length > 0 && (
              <div className="quick-view-variants">
                <span className="quick-view-section-label">
                  Chọn phiên bản{activeVariant?.name ? ` (${activeVariant.name})` : ''}
                </span>
                <div className="quick-view-variant-list">
                  {product.variants.map((variant) => {
                    const active = variant.id === activeVariant?.id
                    return (
                      <button
                        aria-pressed={active}
                        className={`quick-view-variant-btn ${active ? 'is-selected' : ''}`}
                        key={variant.id}
                        onClick={() => {
                          setSelectedVariantId(variant.id)
                          setQuantity(1)
                        }}
                        type="button"
                      >
                        <span
                          className="detail-color-dot"
                          style={{ backgroundColor: resolveColorSwatchHex(variant.color || variant.name, variant.colorHex) }}
                        />
                        <span>{variant.name}</span>
                        <strong>{formatVnd(getVariantPricing(variant).effectivePrice)}</strong>
                      </button>
                    )
                  })}
                </div>
              </div>
            )}

            {quickSpecs.length > 0 && (
              <dl className="quick-view-specs">
                {quickSpecs.map((item) => (
                  <div key={item.label}>
                    <dt>{item.label}</dt>
                    <dd>{item.value}</dd>
                  </div>
                ))}
              </dl>
            )}

            <div className="quick-view-actions">
              <div aria-label="Chọn số lượng" className="detail-qty-stepper">
                <button
                  aria-label="Giảm số lượng"
                  disabled={atStockLimit || safeQty <= 1}
                  onClick={() => setQuantity((prev) => Math.max(1, prev - 1))}
                  type="button"
                >
                  <Minus size={14} />
                </button>
                <span>{atStockLimit ? 0 : safeQty}</span>
                <button
                  aria-label="Tăng số lượng"
                  disabled={atStockLimit || safeQty >= maxQty}
                  onClick={() => setQuantity((prev) => Math.min(maxQty, prev + 1))}
                  type="button"
                >
                  <Plus size={14} />
                </button>
              </div>

              <button
                className={`detail-add-cart-btn ${justAdded ? 'is-added' : ''}`}
                disabled={atStockLimit || isAdding || cartBusy}
                onClick={handleAddClick}
                title={inStock && atStockLimit ? 'Đã đủ tồn kho trong giỏ hàng' : undefined}
                type="button"
              >
                {justAdded ? (
                  <>
                    <Check size={17} />
                    <span>Đã thêm</span>
                  </>
                ) : (
                  <>
                    <ShoppingCart size={17} />
                    <span>{isAdding ? 'Đang thêm...' : !inStock ? 'Hết hàng' : atStockLimit ? 'Đã đủ trong giỏ' : 'Thêm vào giỏ'}</span>
                  </>
                )}
              </button>
            </div>

            <div className="quick-view-footer-links">
              <div className="quick-view-secondary-btns">
                <button
                  aria-pressed={isWishlisted}
                  className={`detail-pill-btn ${isWishlisted ? 'is-wishlisted' : ''}`}
                  disabled={wishlistBusy}
                  onClick={() => onToggleWishlist(product)}
                  type="button"
                >
                  <Heart fill={isWishlisted ? 'currentColor' : 'none'} size={14} />
                  <span>{isWishlisted ? 'Đã thích' : 'Yêu thích'}</span>
                </button>
                <button
                  aria-pressed={isCompared}
                  className={`detail-pill-btn ${isCompared ? 'is-compared' : ''}`}
                  onClick={() => onToggleCompare(product)}
                  type="button"
                >
                  <ArrowLeftRight size={14} />
                  <span>{isCompared ? 'Đang so sánh' : 'So sánh'}</span>
                </button>
              </div>

              <Link className="quick-view-detail-link" onClick={onClose} to={detailUrl}>
                <span>Xem chi tiết đầy đủ</span>
                <ArrowUpRight size={15} />
              </Link>
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}

export default ProductQuickViewModal
