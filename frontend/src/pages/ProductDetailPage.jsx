import { useCallback, useEffect, useRef, useState } from 'react'
import { ArrowLeft, ArrowLeftRight, ChevronRight, Heart, RotateCcw, SearchX, ShoppingCart } from 'lucide-react'
import { toast } from 'react-toastify'
import { Link, useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router-dom'
import CatalogProductCard from '../components/catalog/CatalogProductCard'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import ProductBuyBox from '../components/detail/ProductBuyBox'
import ProductGallery from '../components/detail/ProductGallery'
import ProductSpecsSection from '../components/detail/ProductSpecsSection'
import { fetchProductDetailWithRelated } from '../services/productDetailService'
import { getVariantPricing } from '../utils/flashSale'
import { formatVnd } from '../utils/formatters'
import {
  clearCompareItems,
  getCompareItems,
  removeCompareItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
} from '../utils/productStorage'
import '../styles/catalog.css'
import '../styles/productPages.css'

function ProductDetailPage() {
  const { slug } = useParams()
  const [searchParams] = useSearchParams()
  const navigate = useNavigate()
  const outlet = useOutletContext()

  const [detailState, setDetailState] = useState(null)
  const [retry, setRetry] = useState(0)
  const [variantChoice, setVariantChoice] = useState({ slug: null, id: null })
  const [compareItems, setCompareItems] = useState(() => getCompareItems())
  const [isAddingSticky, setIsAddingSticky] = useState(false)
  const mainImageRef = useRef(null)
  const addingStickyRef = useRef(false)
  const refreshingRef = useRef(false)

  const currentDetail =
    detailState?.slug === slug && detailState.retry === retry ? detailState : null
  const product = currentDetail?.product ?? null

  const refreshDetailSilently = useCallback(async () => {
    if (refreshingRef.current) return
    refreshingRef.current = true
    try {
      const res = await fetchProductDetailWithRelated(slug)
      setDetailState((prev) =>
        prev?.slug === slug && prev.retry === retry
          ? { slug, retry, product: res.product, source: res.source, failed: false }
          : prev,
      )
    } catch {
      // Keep current product detail rendered if silent refresh fails.
    } finally {
      refreshingRef.current = false
    }
  }, [slug, retry])

  const handleReviewsChanged = useCallback((summary) => {
    if (!summary) return
    setDetailState((prev) => {
      if (!prev?.product || prev.slug !== slug) return prev
      return {
        ...prev,
        product: {
          ...prev.product,
          rating: Number(summary.average ?? prev.product.rating),
          reviewCount: Number(summary.count ?? summary.totalCount ?? summary.total ?? prev.product.reviewCount),
        },
      }
    })
  }, [slug])

  useEffect(() => {
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }, [slug])

  useEffect(() => {
    const controller = new AbortController()
    fetchProductDetailWithRelated(slug, controller.signal)
      .then((res) => {
        if (controller.signal.aborted) return
        setDetailState({ slug, retry, product: res.product, source: res.source, failed: false })
      })
      .catch((error) => {
        if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
          return
        }
        setDetailState({ slug, retry, product: null, source: 'api', failed: true })
      })
    return () => controller.abort()
  }, [slug, retry])

  useEffect(() => {
    function syncStorage() {
      setCompareItems(getCompareItems())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncStorage)
    return () => {
      window.removeEventListener(STORAGE_SYNC_EVENT, syncStorage)
    }
  }, [])

  if (!currentDetail) {
    return (
      <div className="product-subpage">
        <div className="catalog-container">
          <div className="catalog-empty-state" role="status">
            <p>Đang tải chi tiết sản phẩm…</p>
          </div>
        </div>
      </div>
    )
  }

  if (currentDetail.failed) {
    return (
      <div className="product-subpage">
        <div className="catalog-container">
          <div className="catalog-empty-state" role="alert">
            <h2>Không thể tải chi tiết sản phẩm</h2>
            <p>Kết nối máy chủ đang gặp sự cố. Vui lòng thử lại sau ít giây.</p>
            <button
              className="catalog-empty-reset-btn"
              onClick={() => setRetry((prev) => prev + 1)}
              type="button"
            >
              <RotateCcw size={16} />
              <span>Thử lại</span>
            </button>
          </div>
        </div>
      </div>
    )
  }

  if (!product) {
    return (
      <div className="product-subpage">
        <div className="catalog-container">
          <div className="catalog-empty-state">
            <div className="catalog-empty-icon">
              <SearchX size={34} />
            </div>
            <h2>Không tìm thấy sản phẩm</h2>
            <p>
              Sản phẩm bạn đang tìm có thể đã đổi đường dẫn hoặc tạm ngừng kinh doanh. Hãy quay lại
              trang danh mục để xem các thiết bị mới nhất.
            </p>
            <Link className="catalog-empty-reset-btn" style={{ textDecoration: 'none' }} to="/products">
              <ArrowLeft size={16} />
              <span>Quay lại Danh mục sản phẩm</span>
            </Link>
          </div>
        </div>
      </div>
    )
  }

  const variants = product.variants || []
  const defaultVariant =
    product.defaultVariant || variants.find((variant) => variant.stockQuantity > 0) || variants[0]
  const urlVariantId = Number(searchParams.get('variant'))
  const preferredVariantId =
    variantChoice.slug === product.slug
      ? variantChoice.id
      : Number.isFinite(urlVariantId) && urlVariantId > 0
        ? urlVariantId
        : null
  const activeVariant =
    variants.find((variant) => variant.id === preferredVariantId) || defaultVariant
  const activeInStock = Boolean(activeVariant && activeVariant.stockQuantity > 0)
  const activeInCartQty = activeVariant
    ? (outlet?.cartItems || []).reduce(
        (sum, item) => sum + (item.variantId === activeVariant.id ? item.quantity : 0),
        0,
      )
    : 0
  const activeAtStockLimit = !activeInStock || activeInCartQty >= (activeVariant?.stockQuantity ?? 0)
  const wishlistBusy = Boolean(outlet?.wishlist?.busy || outlet?.wishlist?.loading)

  const activePricing = getVariantPricing(activeVariant)
  const discountPercent = activePricing.discountPercent
  const wishlistIds = new Set(outlet.wishlist.entries.map((item) => item.id))
  const compareIds = new Set(compareItems.map((item) => item.id))

  function handleToggleWishlist(targetProduct) {
    return outlet.wishlist.toggle(targetProduct.id)
  }

  function handleToggleCompare(targetProduct) {
    const res = toggleCompareItem(targetProduct)
    setCompareItems(res.items)
    if (res.limitReached) {
      toast.warn('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.', { toastId: 'compare-limit' })
      return
    }
    toast.info(
      res.added
        ? `Đã thêm “${targetProduct.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${targetProduct.name}” khỏi so sánh`,
      { toastId: `compare-${targetProduct.id}` },
    )
  }

  function handleAddToCart(targetProduct, variant, qty = 1, imageEl = mainImageRef.current) {
    return outlet?.addToCart?.(targetProduct, variant, imageEl, { quantity: qty })
  }

  async function handleBuyNow(targetProduct, variant, qty) {
    const added = await outlet?.addToCart?.(targetProduct, variant, mainImageRef.current, {
      quantity: qty,
      silent: true,
    })
    if (added) {
      navigate('/checkout')
    }
  }

  async function handleStickyAddToCart() {
    if (activeAtStockLimit || !activeVariant || addingStickyRef.current || outlet?.cartBusy) return
    addingStickyRef.current = true
    setIsAddingSticky(true)
    try {
      await handleAddToCart(product, activeVariant, 1)
    } finally {
      addingStickyRef.current = false
      setIsAddingSticky(false)
    }
  }

  const authenticityLabel =
    product.brandSlug === 'apple' && product.categorySlug === 'dien-thoai'
      ? 'CHÍNH HÃNG VN/A'
      : 'CHÍNH HÃNG 100%'

  return (
    <div className="product-subpage is-detail-page">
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
          <Link to={`/categories/${product.categorySlug}`}>{product.categoryName}</Link>
          <ChevronRight size={14} />
          <span aria-current="page">{product.name}</span>
        </nav>

        <section className="detail-hero-card">
          <ProductGallery
            authenticityLabel={authenticityLabel}
            badge={product.badge}
            colorHex={activeVariant?.colorHex}
            discountPercent={discountPercent}
            gallery={product.gallery}
            key={product.slug}
            mainImageRef={mainImageRef}
            productName={product.name}
          />
          {activeVariant && (
            <ProductBuyBox
              activeVariant={activeVariant}
              cartBusy={Boolean(outlet?.cartBusy)}
              inCartQty={activeInCartQty}
              isCompared={compareIds.has(product.id)}
              isWishlisted={wishlistIds.has(product.id)}
              key={`${product.slug}-buybox`}
              onAddToCart={handleAddToCart}
              onBuyNow={handleBuyNow}
              onFlashSaleExpired={refreshDetailSilently}
              onSelectVariant={(nextId) => setVariantChoice({ slug: product.slug, id: nextId })}
              onToggleCompare={handleToggleCompare}
              onToggleWishlist={handleToggleWishlist}
              product={product}
              wishlistBusy={wishlistBusy}
            />
          )}
        </section>

        <ProductSpecsSection
          key={`${product.slug}-specs`}
          onReviewsChanged={handleReviewsChanged}
          product={product}
        />

        {(product.relatedProducts?.length ?? 0) > 0 && (
          <section className="detail-related-section">
            <div className="detail-related-header">
              <div>
                <h2>Sản phẩm tương tự</h2>
                <p>Các thiết bị cùng danh mục hoặc thương hiệu bạn có thể quan tâm</p>
              </div>
              <Link className="detail-view-all-link" to={`/categories/${product.categorySlug}`}>
                Xem tất cả {product.categoryName} <ChevronRight size={15} />
              </Link>
            </div>

            <div className="detail-related-grid">
              {product.relatedProducts.map((related, index) => (
                <CatalogProductCard
                  cartBusy={Boolean(outlet?.cartBusy)}
                  cartItems={outlet?.cartItems}
                  index={index}
                  isCompared={compareIds.has(related.id)}
                  isWishlisted={wishlistIds.has(related.id)}
                  wishlistBusy={wishlistBusy}
                  key={related.id}
                  onAddToCart={(prod, variant, imgEl) => handleAddToCart(prod, variant, 1, imgEl)}
                  onToggleCompare={handleToggleCompare}
                  onToggleWishlist={handleToggleWishlist}
                  product={related}
                  viewMode="grid"
                />
              ))}
            </div>
          </section>
        )}
      </div>

      <div className="detail-mobile-sticky-bar">
        <button
          aria-label={wishlistIds.has(product.id) ? 'Bỏ yêu thích' : 'Yêu thích'}
          aria-pressed={wishlistIds.has(product.id)}
          className={`mobile-sticky-icon-btn ${wishlistIds.has(product.id) ? 'is-wishlisted' : ''}`}
          disabled={wishlistBusy}
          onClick={() => handleToggleWishlist(product)}
          type="button"
        >
          <Heart fill={wishlistIds.has(product.id) ? 'currentColor' : 'none'} size={18} />
        </button>
        <button
          aria-label={compareIds.has(product.id) ? 'Bỏ so sánh' : 'So sánh'}
          aria-pressed={compareIds.has(product.id)}
          className={`mobile-sticky-icon-btn ${compareIds.has(product.id) ? 'is-compared' : ''}`}
          onClick={() => handleToggleCompare(product)}
          type="button"
        >
          <ArrowLeftRight size={18} />
        </button>
        <button
          className="mobile-sticky-cta-btn"
          data-cart-anchor="true"
          data-variant-id={activeVariant?.id}
          disabled={activeAtStockLimit || isAddingSticky || Boolean(outlet?.cartBusy)}
          onClick={handleStickyAddToCart}
          type="button"
        >
          <ShoppingCart size={16} />
          <span>
            {isAddingSticky
              ? 'Đang thêm…'
              : !activeInStock
                ? 'Tạm hết hàng'
                : activeAtStockLimit
                  ? 'Đã đủ trong giỏ'
                  : `Thêm vào giỏ · ${formatVnd(activePricing.effectivePrice)}`}
          </span>
        </button>
      </div>

      <CompareFloatingDock
        items={compareItems}
        onClear={() => setCompareItems(clearCompareItems())}
        onCompareNow={() => navigate('/compare')}
        onRemove={(id) => setCompareItems(removeCompareItem(id))}
      />
    </div>
  )
}

export default ProductDetailPage
