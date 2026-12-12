import { useEffect, useMemo, useRef, useState } from 'react'
import { ArrowLeft, ArrowLeftRight, ChevronRight, Heart, SearchX, ShoppingCart } from 'lucide-react'
import { Link, useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router-dom'
import CatalogProductCard from '../components/catalog/CatalogProductCard'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import ProductBuyBox from '../components/detail/ProductBuyBox'
import ProductGallery from '../components/detail/ProductGallery'
import ProductSpecsSection from '../components/detail/ProductSpecsSection'
import { getProductDetailBySlug } from '../services/productDetailService'
import { calcDiscountPercent, formatVnd } from '../utils/formatters'
import {
  clearCompareItems,
  getCompareItems,
  getWishlistItems,
  removeCompareItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
  toggleWishlistItem,
} from '../utils/productStorage'
import '../styles/catalog.css'
import '../styles/productPages.css'

function ProductDetailPage() {
  const { slug } = useParams()
  const [searchParams] = useSearchParams()
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const product = useMemo(() => getProductDetailBySlug(slug), [slug])

  const [variantChoice, setVariantChoice] = useState({ slug: null, id: null })
  const [wishlist, setWishlist] = useState(() => getWishlistItems())
  const [compareItems, setCompareItems] = useState(() => getCompareItems())
  const [toastMessage, setToastMessage] = useState('')
  const toastTimerRef = useRef(null)

  useEffect(() => {
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }, [slug])

  useEffect(() => {
    function syncStorage() {
      setWishlist(getWishlistItems())
      setCompareItems(getCompareItems())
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

  const defaultVariant =
    product.variants.find((variant) => variant.stockQuantity > 0) || product.variants[0]
  const urlVariantId = Number(searchParams.get('variant'))
  const preferredVariantId =
    variantChoice.slug === product.slug
      ? variantChoice.id
      : Number.isFinite(urlVariantId) && urlVariantId > 0
        ? urlVariantId
        : null
  const activeVariant =
    product.variants.find((variant) => variant.id === preferredVariantId) || defaultVariant
  const activeInStock = activeVariant.stockQuantity > 0

  const discountPercent = calcDiscountPercent(activeVariant.price, activeVariant.originalPrice)
  const wishlistIds = new Set(wishlist.map((item) => item.id))
  const compareIds = new Set(compareItems.map((item) => item.id))

  function handleToggleWishlist(targetProduct) {
    const res = toggleWishlistItem(targetProduct)
    setWishlist(res.items)
    showToast(
      res.added
        ? `Đã lưu “${targetProduct.name}” vào yêu thích`
        : `Đã bỏ “${targetProduct.name}” khỏi yêu thích`,
    )
  }

  function handleToggleCompare(targetProduct) {
    const res = toggleCompareItem(targetProduct)
    setCompareItems(res.items)
    if (res.limitReached) {
      showToast('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.')
      return
    }
    showToast(
      res.added
        ? `Đã thêm “${targetProduct.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${targetProduct.name}” khỏi so sánh`,
    )
  }

  function handleAddToCart(targetProduct, variant, qty = 1) {
    for (let i = 0; i < qty; i += 1) {
      outlet?.addToCart?.()
    }
    showToast(`Đã thêm ${qty} × ${targetProduct.name} (${variant.name}) vào giỏ hàng`)
  }

  function handleBuyNow(targetProduct, variant, qty) {
    handleAddToCart(targetProduct, variant, qty)
    showToast(
      `Đã thêm ${targetProduct.name} (${variant.name}) — Trang Thanh toán sẽ được ghép ở bước tiếp theo.`,
    )
  }

  return (
    <div className="product-subpage is-detail-page">
      <div className="catalog-container">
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
            badge={product.badge}
            discountPercent={discountPercent}
            gallery={product.gallery}
            key={product.slug}
            productName={product.name}
          />
          <ProductBuyBox
            activeVariant={activeVariant}
            isCompared={compareIds.has(product.id)}
            isWishlisted={wishlistIds.has(product.id)}
            key={`${product.slug}-buybox`}
            onAddToCart={handleAddToCart}
            onBuyNow={handleBuyNow}
            onSelectVariant={(nextId) => setVariantChoice({ slug: product.slug, id: nextId })}
            onToggleCompare={handleToggleCompare}
            onToggleWishlist={handleToggleWishlist}
            product={product}
          />
        </section>

        <ProductSpecsSection key={`${product.slug}-specs`} product={product} />

        {product.relatedProducts.length > 0 && (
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
                  index={index}
                  isCompared={compareIds.has(related.id)}
                  isWishlisted={wishlistIds.has(related.id)}
                  key={related.id}
                  onAddToCart={(prod, variant) => handleAddToCart(prod, variant, 1)}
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
          data-variant-id={activeVariant.id}
          disabled={!activeInStock}
          onClick={() => handleAddToCart(product, activeVariant, 1)}
          type="button"
        >
          <ShoppingCart size={16} />
          <span>
            {activeInStock ? `Thêm vào giỏ · ${formatVnd(activeVariant.price)}` : 'Tạm hết hàng'}
          </span>
        </button>
      </div>

      <CompareFloatingDock
        items={compareItems}
        onClear={() => setCompareItems(clearCompareItems())}
        onCompareNow={() => navigate('/compare')}
        onRemove={(id) => setCompareItems(removeCompareItem(id))}
      />

      {toastMessage && (
        <div aria-live="polite" className="catalog-toast" role="status">
          {toastMessage}
        </div>
      )}
    </div>
  )
}

export default ProductDetailPage
