import { useEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowLeftRight,
  Check,
  Clock,
  Heart,
  Minus,
  Plus,
  RefreshCw,
  ShieldCheck,
  ShoppingCart,
  Star,
  Truck,
  Zap,
} from 'lucide-react'
import { formatCountdown, getVariantPricing } from '../../utils/flashSale'
import { formatVnd } from '../../utils/formatters'
import { resolveColorSwatchHex } from '../../utils/productSpecs'
import '../../styles/flashSale.css'

function ProductBuyBox({
  activeVariant,
  cartBusy = false,
  inCartQty = 0,
  isCompared,
  isWishlisted,
  onAddToCart,
  onBuyNow,
  onFlashSaleExpired,
  onSelectVariant,
  onToggleCompare,
  onToggleWishlist,
  product,
  wishlistBusy = false,
}) {
  const [quantity, setQuantity] = useState(1)
  const [justAdded, setJustAdded] = useState(false)
  const [isAdding, setIsAdding] = useState(false)
  const [isBuyingNow, setIsBuyingNow] = useState(false)
  const timerRef = useRef(null)
  const addingRef = useRef(false)
  const buyingNowRef = useRef(false)

  useEffect(() => {
    return () => {
      if (timerRef.current) window.clearTimeout(timerRef.current)
    }
  }, [])

  const storageOptions = useMemo(() => {
    const seen = new Map()
    for (const variant of product.variants) {
      if (!variant.storage) continue
      const variantPrice = getVariantPricing(variant).effectivePrice
      const existing = seen.get(variant.storage)
      if (!existing || variantPrice < existing.price) {
        seen.set(variant.storage, { storage: variant.storage, price: variantPrice })
      }
    }
    return [...seen.values()]
  }, [product.variants])

  const colorOptions = useMemo(() => {
    const seen = new Map()
    for (const variant of product.variants) {
      const key = variant.color || variant.name
      if (!seen.has(key)) {
        seen.set(key, {
          color: key,
          colorHex: resolveColorSwatchHex(key, variant.colorHex),
        })
      }
    }
    return [...seen.values()]
  }, [product.variants])

  const pricing = getVariantPricing(activeVariant)
  const discount = pricing.discountPercent
  const inStock = activeVariant.stockQuantity > 0
  const remainingToAdd = Math.max(0, activeVariant.stockQuantity - inCartQty)
  const atStockLimit = !inStock || remainingToAdd === 0
  const maxQty = Math.max(1, remainingToAdd)
  const safeQuantity = Math.min(quantity, maxQty)
  const installmentMonthly = Math.round(pricing.effectivePrice / 12)
  const [nowMs, setNowMs] = useState(() => Date.now())
  const expiredNotifiedRef = useRef(null)

  useEffect(() => {
    if (!pricing.isFlashSale || !pricing.flashSaleEndsAt) return undefined
    const endsAt = pricing.flashSaleEndsAt
    const timer = window.setInterval(() => {
      const current = Date.now()
      setNowMs(current)
      if (formatCountdown(endsAt, current)?.expired) {
        window.clearInterval(timer)
        if (expiredNotifiedRef.current !== endsAt) {
          expiredNotifiedRef.current = endsAt
          onFlashSaleExpired?.(endsAt)
        }
      }
    }, 1000)
    return () => window.clearInterval(timer)
  }, [pricing.isFlashSale, pricing.flashSaleEndsAt, onFlashSaleExpired])

  const flashCountdown =
    pricing.isFlashSale && pricing.flashSaleEndsAt
      ? formatCountdown(pricing.flashSaleEndsAt, nowMs)
      : null
  const showActiveFlashSale = pricing.isFlashSale && !flashCountdown?.expired

  function handleSelectStorage(targetStorage) {
    const exactMatch = product.variants.find(
      (variant) => variant.storage === targetStorage && variant.color === activeVariant.color,
    )
    const fallback = product.variants.find((variant) => variant.storage === targetStorage)
    const next = exactMatch || fallback
    if (next) {
      onSelectVariant(next.id)
      setQuantity(1)
    }
  }

  function handleSelectColor(targetColor) {
    const exactMatch = product.variants.find(
      (variant) =>
        (variant.color || variant.name) === targetColor &&
        variant.storage === activeVariant.storage,
    )
    const fallback = product.variants.find(
      (variant) => (variant.color || variant.name) === targetColor,
    )
    const next = exactMatch || fallback
    if (next) {
      onSelectVariant(next.id)
      setQuantity(1)
    }
  }

  async function handleAddClick() {
    if (atStockLimit || addingRef.current || buyingNowRef.current || cartBusy) return
    addingRef.current = true
    setIsAdding(true)
    try {
      const added = await onAddToCart(product, activeVariant, safeQuantity)
      if (!added) return
      setJustAdded(true)
      if (timerRef.current) window.clearTimeout(timerRef.current)
      timerRef.current = window.setTimeout(() => setJustAdded(false), 1400)
    } finally {
      addingRef.current = false
      setIsAdding(false)
    }
  }

  async function handleBuyNowClick() {
    if (atStockLimit || buyingNowRef.current || addingRef.current || cartBusy) return
    buyingNowRef.current = true
    setIsBuyingNow(true)
    try {
      await onBuyNow(product, activeVariant, safeQuantity)
    } finally {
      buyingNowRef.current = false
      setIsBuyingNow(false)
    }
  }

  return (
    <div className="detail-buy-col">
      <div className="detail-meta-top">
        <span className="detail-sku-meta">
          {product.brandName.toUpperCase()} · SKU: {activeVariant.sku}
        </span>
        <div className="detail-meta-pills">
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
      </div>

      <h1 className="detail-product-title">
        {product.name} {activeVariant.storage ? `(${activeVariant.storage})` : ''} — Chính hãng
      </h1>

      <div className="detail-rating-row">
        <div className="detail-stars" aria-label={`Đánh giá ${product.rating} trên 5`}>
          {Array.from({ length: 5 }, (_, idx) => (
            <Star
              fill={idx < Math.round(product.rating) ? 'currentColor' : 'none'}
              key={idx}
              size={15}
            />
          ))}
        </div>
        <span className="detail-rating-text">
          <strong>{product.rating}</strong> ({product.reviewCount} đánh giá) · Đã bán{' '}
          {product.soldCount.toLocaleString('vi-VN')}
        </span>
        <span className={`detail-stock-pill ${inStock ? 'in-stock' : 'out-stock'}`}>
          {inStock ? `● Còn ${activeVariant.stockQuantity} máy tại kho` : '● Tạm hết hàng'}
        </span>
      </div>

      <div className={`detail-price-box ${showActiveFlashSale ? 'is-flash-sale' : ''}`}>
        {showActiveFlashSale && (
          <div className="detail-flash-sale-banner">
            <span>
              <Zap size={14} fill="currentColor" aria-hidden="true" />
              Flash Sale{discount ? ` -${discount}%` : ''}
            </span>
            <div className="detail-flash-sale-meta">
              {pricing.flashSaleRemaining !== null && (
                <span>Còn {pricing.flashSaleRemaining} suất</span>
              )}
              {flashCountdown && !flashCountdown.expired && (
                <span className="detail-flash-sale-timer">
                  <Clock size={12} aria-hidden="true" />
                  {flashCountdown.label}
                </span>
              )}
            </div>
          </div>
        )}
        <div className="detail-price-main">
          <strong>{formatVnd(pricing.effectivePrice)}</strong>
          {pricing.comparePrice && pricing.comparePrice > pricing.effectivePrice && (
            <del>{formatVnd(pricing.comparePrice)}</del>
          )}
          {discount && <span className="badge-discount">-{discount}%</span>}
        </div>
        <div className="detail-installment">
          <Zap size={14} />
          <span>Trả góp 0% chỉ từ {formatVnd(installmentMonthly)}/tháng</span>
        </div>
      </div>

      {storageOptions.length > 0 && (
        <div className="detail-variant-section">
          <div className="detail-variant-header">
            <span>Phiên bản / Dung lượng</span>
            <small>{activeVariant.storage}</small>
          </div>
          <div className="detail-storage-grid">
            {storageOptions.map((item) => {
              const selected = activeVariant.storage === item.storage
              return (
                <button
                  aria-pressed={selected}
                  className={`detail-storage-card ${selected ? 'is-selected' : ''}`}
                  key={item.storage}
                  onClick={() => handleSelectStorage(item.storage)}
                  type="button"
                >
                  <strong>{item.storage}</strong>
                  <span>{formatVnd(item.price)}</span>
                </button>
              )
            })}
          </div>
        </div>
      )}

      {colorOptions.length > 0 && (
        <div className="detail-variant-section">
          <div className="detail-variant-header">
            <span>Màu sắc</span>
            <small>{activeVariant.color || activeVariant.name}</small>
          </div>
          <div className="detail-color-list">
            {colorOptions.map((item) => {
              const selected = (activeVariant.color || activeVariant.name) === item.color
              return (
                <button
                  aria-pressed={selected}
                  className={`detail-color-chip ${selected ? 'is-selected' : ''}`}
                  key={item.color}
                  onClick={() => handleSelectColor(item.color)}
                  type="button"
                >
                  <span className="detail-color-dot" style={{ backgroundColor: item.colorHex }} />
                  <span>{item.color}</span>
                </button>
              )
            })}
          </div>
        </div>
      )}

      <div className="detail-actions-row">
        <div aria-label="Chọn số lượng" className="detail-qty-stepper">
          <button
            aria-label="Giảm số lượng"
            disabled={atStockLimit || safeQuantity <= 1}
            onClick={() => setQuantity((prev) => Math.max(1, prev - 1))}
            type="button"
          >
            <Minus size={15} />
          </button>
          <span aria-live="polite">{atStockLimit ? 0 : safeQuantity}</span>
          <button
            aria-label="Tăng số lượng"
            disabled={atStockLimit || safeQuantity >= maxQty}
            onClick={() => setQuantity((prev) => Math.min(maxQty, prev + 1))}
            type="button"
          >
            <Plus size={15} />
          </button>
        </div>

        <button
          className={`detail-add-cart-btn ${justAdded ? 'is-added' : ''}`}
          data-cart-anchor="true"
          data-variant-id={activeVariant.id}
          disabled={atStockLimit || isAdding || isBuyingNow || cartBusy}
          onClick={handleAddClick}
          title={inStock && atStockLimit ? 'Đã đủ tồn kho trong giỏ hàng' : undefined}
          type="button"
        >
          {justAdded ? (
            <>
              <Check size={18} />
              <span>Đã thêm vào giỏ</span>
            </>
          ) : (
            <>
              <ShoppingCart size={18} />
              <span>{isAdding ? 'Đang thêm...' : !inStock ? 'Tạm hết hàng' : atStockLimit ? 'Đã đủ trong giỏ' : 'Thêm vào giỏ hàng'}</span>
            </>
          )}
        </button>

        <button
          className="detail-buy-now-btn"
          disabled={atStockLimit || isBuyingNow || isAdding || cartBusy}
          onClick={handleBuyNowClick}
          type="button"
        >
          {isBuyingNow ? 'Đang xử lý...' : 'Mua ngay'}
        </button>
      </div>

      <div className="detail-service-grid">
        <div className="detail-service-item">
          <ShieldCheck size={18} />
          <div>
            <strong>Bảo hành 12 tháng</strong>
            <span>Chính hãng toàn quốc</span>
          </div>
        </div>
        <div className="detail-service-item">
          <RefreshCw size={18} />
          <div>
            <strong>Đổi trả 30 ngày</strong>
            <span>Lỗi NSX 1 đổi 1</span>
          </div>
        </div>
        <div className="detail-service-item">
          <Truck size={18} />
          <div>
            <strong>Giao nhanh 2 giờ</strong>
            <span>Miễn phí từ 500K</span>
          </div>
        </div>
      </div>
    </div>
  )
}

export default ProductBuyBox
