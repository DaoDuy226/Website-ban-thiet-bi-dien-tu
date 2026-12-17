import { useEffect, useRef, useState } from 'react'
import { ArrowLeftRight, Check, Heart, ShoppingCart, Star } from 'lucide-react'
import { calcDiscountPercent, formatVnd } from '../../utils/formatters'

const FALLBACK_SVG =
  'data:image/svg+xml;utf8,' +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" width="400" height="300" viewBox="0 0 400 300" fill="none">' +
      '<rect width="400" height="300" rx="16" fill="#F1F5F9"/>' +
      '<rect x="140" y="55" width="120" height="190" rx="22" fill="#1E293B"/>' +
      '<rect x="150" y="65" width="100" height="170" rx="14" fill="#0F172A"/>' +
      '<circle cx="200" cy="150" r="28" fill="#2563EB" fill-opacity="0.35"/>' +
      '</svg>',
  )

function CatalogProductCard({
  index,
  isCompared,
  isWishlisted,
  onAddToCart,
  onToggleCompare,
  onToggleWishlist,
  product,
  viewMode,
}) {
  const [selectedVariantId, setSelectedVariantId] = useState(
    () => product.defaultVariant?.id ?? product.variants[0]?.id,
  )
  const [justAdded, setJustAdded] = useState(false)
  const [imgSrc, setImgSrc] = useState(product.thumbnailUrl)
  const addedTimerRef = useRef(null)

  useEffect(() => {
    return () => {
      if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
    }
  }, [])

  const activeVariant =
    product.variants.find((variant) => variant.id === selectedVariantId) || product.variants[0]
  const discount = calcDiscountPercent(activeVariant?.price, activeVariant?.originalPrice)
  const inStock = activeVariant?.stockQuantity > 0
  const specPills = product.highlights ?? [
    typeof product.specifications.screen === 'string' ? product.specifications.screen.split(' ')[0] : null,
    product.specifications.ram ? `RAM ${product.specifications.ram}` : null,
    String(product.specifications.refreshRate ?? '') || null,
  ].filter(Boolean)

  async function handleAddClick() {
    if (!inStock) return
    if (!await onAddToCart(product, activeVariant)) return
    setJustAdded(true)
    if (addedTimerRef.current) window.clearTimeout(addedTimerRef.current)
    addedTimerRef.current = window.setTimeout(() => setJustAdded(false), 1300)
  }

  return (
    <article
      className={`catalog-product-card ${viewMode === 'list' ? 'is-list' : ''}`}
      style={{ '--card-delay': `${Math.min(index, 8) * 45}ms` }}
    >
      <div className="catalog-card-stage">
        <img
          alt={activeVariant ? `${product.name} - ${activeVariant.name}` : product.name}
          className="catalog-card-img"
          loading="lazy"
          onError={() => setImgSrc(FALLBACK_SVG)}
          src={imgSrc}
        />

        <div className="catalog-card-badges">
          {discount && <span className="badge-discount">-{discount}%</span>}
          {product.badge && <span className="badge-promo">{product.badge}</span>}
        </div>

        <div className="catalog-card-quick-actions">
          <button
            aria-label={isWishlisted ? `Bỏ thích ${product.name}` : `Yêu thích ${product.name}`}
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

        <h3 className="catalog-card-title">{product.name}</h3>
        <p className="catalog-card-desc">{product.shortDescription}</p>

        <div className="catalog-spec-pills">
          {specPills.map((item) => (
            <span key={item}>{item}</span>
          ))}
        </div>

        <div className="catalog-variant-row">
          <div className="catalog-swatch-group">
            {product.variants.map((variant) => {
              const active = variant.id === activeVariant.id
              return (
                <button
                  aria-label={`Chọn phiên bản ${variant.name}`}
                  aria-pressed={active}
                  className={`catalog-swatch-btn ${active ? 'is-active' : ''}`}
                  key={variant.id}
                  onClick={() => setSelectedVariantId(variant.id)}
                  title={`${variant.name} — ${formatVnd(variant.price)}`}
                  type="button"
                >
                  <span style={{ backgroundColor: variant.colorHex || '#64748B' }} />
                </button>
              )
            })}
          </div>
          {activeVariant?.storage && <span className="catalog-storage-tag">{activeVariant.storage}</span>}
        </div>

        <div className="catalog-card-footer">
          <div className="catalog-price-block">
            <div className="catalog-price-main">
              <strong>{formatVnd(activeVariant?.price ?? product.minPrice)}</strong>
              {activeVariant?.originalPrice && activeVariant.originalPrice > activeVariant.price && (
                <del>{formatVnd(activeVariant.originalPrice)}</del>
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
            disabled={!inStock}
            onClick={handleAddClick}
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
                <span>{inStock ? 'Thêm vào giỏ' : 'Hết hàng'}</span>
              </>
            )}
          </button>
        </div>
      </div>
    </article>
  )
}

export default CatalogProductCard
