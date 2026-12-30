import { useEffect, useRef, useState } from 'react'
import { ArrowLeftRight, Check, Eye, Heart, ShoppingCart, Star, Zap } from 'lucide-react'
import { Link } from 'react-router-dom'
import { getVariantPricing } from '../../utils/flashSale'
import { formatVnd } from '../../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import { extractProductHighlights, resolveColorSwatchHex } from '../../utils/productSpecs'
import '../../styles/flashSale.css'

function CatalogProductCard({
  cartBusy = false,
  cartItems = [],
  index,
  isCompared,
  isWishlisted,
  wishlistBusy,
  onAddToCart,
  onQuickView,
  onToggleCompare,
  onToggleWishlist,
  product,
  viewMode,
}) {
  const [selectedVariantId, setSelectedVariantId] = useState(
    () => product.defaultVariant?.id ?? product.variants[0]?.id,
  )
  const [justAdded, setJustAdded] = useState(false)
  const [isAdding, setIsAdding] = useState(false)
  const [failedSrc, setFailedSrc] = useState(null)
  const imgRef = useRef(null)
  const addedTimerRef = useRef(null)
  const addingRef = useRef(false)

  useEffect(() => {
    return () => {
      if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
    }
  }, [])

  const activeVariant =
    product.variants.find((variant) => variant.id === selectedVariantId) || product.variants[0]
  const pricing = getVariantPricing(activeVariant)
  const discount = pricing.discountPercent
  const displayPrice = activeVariant ? pricing.effectivePrice : product.minPrice
  const comparePrice = activeVariant ? pricing.comparePrice : null
  const inStock = (activeVariant?.stockQuantity ?? 0) > 0
  const inCartQty = activeVariant
    ? cartItems.reduce((sum, item) => sum + (item.variantId === activeVariant.id ? item.quantity : 0), 0)
    : 0
  const atStockLimit = !inStock || inCartQty >= (activeVariant?.stockQuantity ?? 0)
  const imgSrc =
    !product.thumbnailUrl || failedSrc === product.thumbnailUrl
      ? PRODUCT_FALLBACK_SVG
      : product.thumbnailUrl
  const specPills = extractProductHighlights(product)

  async function handleAddClick() {
    if (atStockLimit || addingRef.current || cartBusy) return
    addingRef.current = true
    setIsAdding(true)
    try {
      if (!(await onAddToCart(product, activeVariant, imgRef.current))) return
      setJustAdded(true)
      if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
      addedTimerRef.current = window.setTimeout(() => setJustAdded(false), 1300)
    } finally {
      addingRef.current = false
      setIsAdding(false)
    }
  }

  const detailUrl = activeVariant
    ? `/products/${product.slug}?variant=${activeVariant.id}`
    : `/products/${product.slug}`

  return (
    <article
      className={`catalog-product-card ${viewMode === 'list' ? 'is-list' : ''}`}
      style={{ '--card-delay': `${Math.min(index, 8) * 45}ms` }}
    >
      <div className="catalog-card-stage">
        <Link className="catalog-card-img-link" to={detailUrl}>
          <img
            alt={activeVariant ? `${product.name} - ${activeVariant.name}` : product.name}
            className="catalog-card-img"
            loading="lazy"
            onError={() => setFailedSrc(product.thumbnailUrl)}
            ref={imgRef}
            src={imgSrc}
          />
        </Link>

        <div className="catalog-card-badges">
          {pricing.isFlashSale && (
            <span className="badge-flash-sale">
              <Zap size={11} fill="currentColor" aria-hidden="true" /> Flash Sale
            </span>
          )}
          {discount && <span className="badge-discount">-{discount}%</span>}
          {product.badge && <span className="badge-promo">{product.badge}</span>}
        </div>

        <div className="catalog-card-quick-actions">
          <button
            aria-label={isWishlisted ? `Bỏ thích ${product.name}` : `Yêu thích ${product.name}`}
            disabled={wishlistBusy}
            aria-pressed={isWishlisted}
            className={`quick-circle-btn ${isWishlisted ? 'is-wishlisted' : ''}`}
            onClick={() => onToggleWishlist(product)}
            title={isWishlisted ? 'Đã yêu thích' : 'Thêm vào yêu thích'}
            type="button"
          >
            <Heart fill={isWishlisted ? 'currentColor' : 'none'} size={15} />
          </button>

          <button
            aria-label={isCompared ? `Bỏ so sánh ${product.name}` : `So sánh ${product.name}`}
            aria-pressed={isCompared}
            className={`quick-circle-btn ${isCompared ? 'is-compared' : ''}`}
            onClick={() => onToggleCompare(product)}
            title={isCompared ? 'Đang trong danh sách so sánh' : 'So sánh sản phẩm'}
            type="button"
          >
            <ArrowLeftRight size={15} />
          </button>
        </div>

        {onQuickView && (
          <button
            aria-label={`Xem nhanh ${product.name}`}
            className="catalog-quickview-btn"
            onClick={() => onQuickView(product, activeVariant)}
            type="button"
          >
            <Eye size={14} />
            <span>Xem nhanh</span>
          </button>
        )}
      </div>

      <div className="catalog-card-body">
        <div className="catalog-card-meta">
          <span className="catalog-card-brand">
            {product.brandName.toUpperCase()} · {product.categoryName}
          </span>
          <span className="catalog-card-rating">
            <Star fill="currentColor" size={13} />
            <strong>{product.rating}</strong>
            <span>({product.reviewCount})</span>
          </span>
        </div>

        <h3 className="catalog-card-title">
          <Link className="catalog-card-title-link" to={detailUrl}>
            {product.name}
          </Link>
        </h3>
        <p className="catalog-card-desc">{product.shortDescription}</p>

        <div className="catalog-spec-pills">
          {specPills.map((item) => (
            <span key={item}>{item}</span>
          ))}
        </div>

        <div className="catalog-variant-row">
          <div className="catalog-swatch-group">
            {product.variants.map((variant) => {
              const active = variant.id === activeVariant?.id
              return (
                <button
                  aria-label={`Chọn phiên bản ${variant.name}`}
                  aria-pressed={active}
                  className={`catalog-swatch-btn ${active ? 'is-active' : ''}`}
                  key={variant.id}
                  onClick={() => setSelectedVariantId(variant.id)}
                  title={`${variant.name} — ${formatVnd(getVariantPricing(variant).effectivePrice)}${getVariantPricing(variant).isFlashSale ? ' (Flash Sale)' : ''}`}
                  type="button"
                >
                  <span style={{ backgroundColor: resolveColorSwatchHex(variant.color || variant.name, variant.colorHex) }} />
                </button>
              )
            })}
          </div>
          {activeVariant?.storage && <span className="catalog-storage-tag">{activeVariant.storage}</span>}
        </div>

        <div className="catalog-card-footer">
          <div className="catalog-price-block">
            <div className="catalog-price-main">
              <strong className={pricing.isFlashSale ? 'is-flash-sale' : ''}>{formatVnd(displayPrice)}</strong>
              {comparePrice && comparePrice > displayPrice && (
                <del>{formatVnd(comparePrice)}</del>
              )}
            </div>
            <span className={`catalog-stock-state ${inStock ? 'in-stock' : 'out-stock'}`}>
              {inStock ? `● Còn ${activeVariant.stockQuantity} máy` : '● Tạm hết hàng'}
            </span>
          </div>

          <button
            className={`catalog-add-cart-btn ${justAdded ? 'is-added' : ''}`}
            data-cart-anchor="true"
            data-variant-id={activeVariant?.id}
            disabled={atStockLimit || isAdding || cartBusy}
            onClick={handleAddClick}
            title={inStock && atStockLimit ? 'Đã đủ tồn kho trong giỏ hàng' : undefined}
            type="button"
          >
            {justAdded ? (
              <>
                <Check size={16} />
                <span>Đã thêm</span>
              </>
            ) : (
              <>
                <ShoppingCart size={16} />
                <span>{isAdding ? 'Đang thêm...' : !inStock ? 'Hết hàng' : atStockLimit ? 'Đủ trong giỏ' : 'Thêm vào giỏ'}</span>
              </>
            )}
          </button>
        </div>
      </div>
    </article>
  )
}

export default CatalogProductCard
