import { useEffect, useRef, useState } from 'react'
import AOS from 'aos'
import { A11y, Keyboard, Navigation, Pagination } from 'swiper/modules'
import { Swiper, SwiperSlide } from 'swiper/react'
import 'aos/dist/aos.css'
import 'swiper/css'
import 'swiper/css/a11y'
import 'swiper/css/navigation'
import 'swiper/css/pagination'
import {
  ArrowUpRight,
  Check,
  ChevronRight,
  Heart,
  Search,
  ShieldCheck,
  Sparkles,
  Star,
  Truck,
  Zap,
} from 'lucide-react'
import { Link, useOutletContext, useSearchParams } from 'react-router-dom'
import FlashSaleSection from '../components/home/FlashSaleSection'
import { bannerLink, getBanners } from '../services/bannerService'
import { apiClient } from '../api/client'
import { getVariantPricing } from '../utils/flashSale'
import { formatVnd } from '../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'

const formatPrice = (price) => formatVnd(price ?? 0)

function BannerAction({ value }) {
  const url = bannerLink(value)
  if (!url) return null
  const content = <>Khám phá ngay <ArrowUpRight size={17} /></>
  return url.startsWith('/')
    ? <Link className="button-primary" to={url}>{content}</Link>
    : <a className="button-primary" href={url}>{content}</a>
}
function ProductCard({ onAdd, product }) {
  const imageRef = useRef(null)
  const [failedSrc, setFailedSrc] = useState(null)
  const { cartItems, cartBusy, wishlist } = useOutletContext()
  const saved = wishlist.entries.some((item) => item.id === product.id)
  const variant = product.defaultVariant
  const pricing = getVariantPricing(variant)
  const isFlashSale = pricing.isFlashSale
  const displayPrice = variant ? pricing.effectivePrice : product.minPrice
  const comparePrice = variant ? pricing.comparePrice : null
  const atStockLimit = !variant?.stockQuantity || cartItems.some(({ variantId, quantity }) => variantId === variant.id && quantity >= variant.stockQuantity)
  const detailUrl = product.slug
    ? `/products/${product.slug}${variant?.id ? `?variant=${variant.id}` : ''}`
    : '/products'
  const imgSrc =
    !product.thumbnailUrl || failedSrc === product.thumbnailUrl
      ? PRODUCT_FALLBACK_SVG
      : product.thumbnailUrl

  return (
    <article className="product-card">
      <div className="product-image-wrap">
        {isFlashSale && (
          <span className="badge-flash-sale product-flash-tag">
            <Zap size={11} fill="currentColor" aria-hidden="true" /> Flash Sale
          </span>
        )}
        <Link aria-label={product.name} className="product-image-link" to={detailUrl}>
          <img
            alt={product.name}
            className="product-image"
            loading="lazy"
            onError={() => setFailedSrc(product.thumbnailUrl)}
            ref={imageRef}
            src={imgSrc}
          />
        </Link>
        <button
          aria-label={saved ? 'Bỏ yêu thích' : 'Thêm vào yêu thích'}
          aria-pressed={saved} disabled={wishlist.busy || wishlist.loading}
          className={`save-button ${saved ? 'is-saved' : ''}`}
          onClick={() => void wishlist.toggle(product.id)}
          type="button"
        >
          <Heart fill={saved ? 'currentColor' : 'none'} size={18} />
        </button>
      </div>
      <div className="product-info">
        <span className="product-category">{product.categoryName}</span>
        <h3>
          <Link to={detailUrl}>{product.name}</Link>
        </h3>
        <div className="product-rating">
          <Star fill="currentColor" size={14} />
          <strong>{product.rating}</strong>
          <span>({product.reviewCount} đánh giá)</span>
        </div>
        <div className="product-price-row">
          <div>
            <strong className={`product-price ${isFlashSale ? 'is-flash-sale' : ''}`}>{formatPrice(displayPrice)}</strong>
            {comparePrice && comparePrice > displayPrice && <del>{formatPrice(comparePrice)}</del>}
          </div>
          <button
            aria-label={`Thêm ${product.name} vào giỏ`}
            className="add-to-cart"
            disabled={atStockLimit || cartBusy}
            onClick={() => onAdd(product, variant, imageRef.current)}
            title={atStockLimit ? 'Đã đạt số lượng tồn kho' : undefined}
            type="button"
          >
            <span>+</span>
          </button>
        </div>
      </div>
    </article>
  )
}

function HomePage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [activeCategory, setActiveCategory] = useState('Tất cả')
  const [banners, setBanners] = useState([])
  useEffect(() => {
    const controller = new AbortController()
    getBanners({ signal: controller.signal })
      .then((items) => { if (!controller.signal.aborted) setBanners(items) })
      .catch(() => { if (!controller.signal.aborted) setBanners([]) })
    return () => controller.abort()
  }, [])
  const [categories, setCategories] = useState([])
  const [catalog, setCatalog] = useState(null)
  const [retry, setRetry] = useState(0)
  const featuredSlider = useRef(null)
  const query = searchParams.get('q')?.trim() ?? ''
  const category = categories.find((item) => item.name === activeCategory)?.slug

  useEffect(() => {
    const controller = new AbortController()
    apiClient.get('/categories', { signal: controller.signal })
      .then(({ data }) => { if (!controller.signal.aborted) setCategories(data) })
      .catch(() => { if (!controller.signal.aborted) setCategories([]) })
    return () => controller.abort()
  }, [retry])

  useEffect(() => {
    const controller = new AbortController()
    apiClient.get('/products', { params: { q: query || undefined, category, pageSize: 12 }, signal: controller.signal })
      .then(({ data }) => { if (!controller.signal.aborted) setCatalog({ products: data.items, category, query, retry }) })
      .catch(() => { if (!controller.signal.aborted) setCatalog({ failed: true, category, query, retry }) })
    return () => controller.abort()
  }, [category, query, retry])

  useEffect(() => {
    const swiper = featuredSlider.current
    if (swiper && !swiper.destroyed) swiper.slideTo(0, 0)
  }, [activeCategory, query])

  useEffect(() => {
    AOS.init({
      duration: 800,
      once: true,
      disable: () => window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    })
  }, [])

  function clearFilters() {
    setActiveCategory('Tất cả')
    if (searchParams.has('q')) {
      const nextParams = new URLSearchParams(searchParams)
      nextParams.delete('q')
      setSearchParams(nextParams)
    }
  }
  const { addToCart, cartError } = useOutletContext()
  const current = catalog?.query === query && catalog.category === category && catalog.retry === retry ? catalog : null
  const products = current?.products ?? []

  return (
    <div className="home-page">
      {banners.length > 0 && <section className="container home-slider" aria-label="Bộ sưu tập nổi bật">
        <Swiper a11y={{ paginationBulletMessage: 'Xem banner {{index}}' }} keyboard modules={[A11y, Keyboard, Pagination]} pagination={{ clickable: true }}>
          {banners.map((banner) => (
            <SwiperSlide key={banner.id}>
              {({ isActive }) => (
                <div aria-hidden={!isActive} className="hero-section" inert={!isActive}>
                  <div className="hero-copy">
                    <h1>{banner.title}</h1>
                    {banner.subtitle && <p>{banner.subtitle}</p>}
                    <BannerAction value={banner.linkUrl} />
                  </div>
                  {bannerLink(banner.imageUrl) && <div className="hero-art"><img className="img-fluid rounded" src={bannerLink(banner.imageUrl)} alt="" /></div>}
                </div>
              )}
            </SwiperSlide>
          ))}
        </Swiper>
      </section>}

      <section className="container assurance-strip" aria-label="Cam kết dịch vụ">
        <div><span className="assurance-icon"><Truck size={20} /></span><span><strong>Giao hàng nhanh</strong><small>Miễn phí từ 500K</small></span></div>
        <div><span className="assurance-icon"><ShieldCheck size={20} /></span><span><strong>Bảo hành chính hãng</strong><small>An tâm sử dụng</small></span></div>
        <div><span className="assurance-icon"><Check size={20} /></span><span><strong>Đổi trả dễ dàng</strong><small>Trong vòng 30 ngày</small></span></div>
        <div><span className="assurance-icon"><Sparkles size={20} /></span><span><strong>Thanh toán linh hoạt</strong><small>Trả góp 0% lãi suất</small></span></div>
      </section>

      <section className="container category-section" data-aos="fade-up" id="categories">
        <div className="section-heading">
          <div><span className="eyebrow">MỞ RỘNG THẾ GIỚI CỦA BẠN</span><h2>Chọn danh mục</h2></div>
          <a className="button-text" href="#featured">Tất cả sản phẩm <ChevronRight size={17} /></a>
        </div>
        <div className="category-grid">
          {categories.map((category, index) => (
            <button
              className={`category-card category-tone-${index + 1}`}
              key={category.slug}
              onClick={() => {
                setActiveCategory(category.name)
                document.getElementById('featured')?.scrollIntoView({ behavior: 'smooth' })
              }}
              type="button"
            >
              <span className="category-icon" aria-hidden="true">▯</span>
              <span className="category-copy"><strong>{category.name}</strong><small>{category.productCount} sản phẩm</small></span>
              <span className="category-arrow"><ArrowUpRight size={17} /></span>
            </button>
          ))}
        </div>
      </section>

      <section className="deals-banner" id="deals">
        <div className="container deals-inner">
          <div>
            <span className="deals-kicker">MACH SPECIAL · THÁNG 12</span>
            <h2>Mở hộp trải nghiệm.<br /><span>Ưu đãi đến 3 triệu.</span></h2>
            <p>Quà tặng công nghệ cho những kết nối đáng nhớ.</p>
            <a className="button-light" href="#featured">Khám phá ưu đãi <ArrowUpRight size={16} /></a>
          </div>
          <div className="deals-visual" aria-hidden="true">
            <span className="deal-orbit deal-orbit-a" />
            <span className="deal-orbit deal-orbit-b" />
            <span className="deal-device">M</span>
            <span className="deal-sticker">UP<br />TO<br /><strong>3M</strong></span>
          </div>
        </div>
      </section>

      <FlashSaleSection />

      <section className="container featured-section" id="featured">
        <div className="section-heading featured-heading">
          <div><span className="eyebrow">TUYỂN CHỌN CHO BẠN</span><h2>{query ? `Kết quả cho “${searchParams.get('q')}”` : 'Được yêu thích nhất'}</h2></div>
          <Link className="button-text" to="/admin/products">Dành cho quản trị <ChevronRight size={17} /></Link>
        </div>
        <div className="category-filters" aria-label="Lọc theo danh mục">
          {['Tất cả', ...categories.map(({ name }) => name)].map((category) => (
            <button
              aria-pressed={activeCategory === category}
              className={activeCategory === category ? 'filter-chip active' : 'filter-chip'}
              key={category}
              onClick={() => setActiveCategory(category)}
              type="button"
            >
              {category}
            </button>
          ))}
        </div>
        {cartError && <p role="alert">{cartError}</p>}
        {!current ? <p role="status">Đang tải sản phẩm…</p> : current.failed ? (
          <div className="empty-search" role="alert">
            <strong>Không thể tải sản phẩm</strong>
            <button className="button-text" onClick={() => setRetry((value) => value + 1)} type="button">Thử lại</button>
          </div>
        ) : products.length ? (
          <Swiper
            a11y={{ prevSlideMessage: 'Sản phẩm trước', nextSlideMessage: 'Sản phẩm tiếp theo' }}
            breakpoints={{ 480: { slidesPerView: 2 }, 768: { slidesPerView: 3 }, 1200: { slidesPerView: 4 } }}
            className="featured-slider"
            keyboard
            modules={[A11y, Keyboard, Navigation]}
            navigation
            onSwiper={(swiper) => { featuredSlider.current = swiper }}
            slidesPerView={1}
            spaceBetween={15}
            watchSlidesProgress
          >
            {products.map((product) => (
              <SwiperSlide key={product.id}>
                {({ isVisible }) => (
                  <div inert={!isVisible}><ProductCard onAdd={addToCart} product={product} /></div>
                )}
              </SwiperSlide>
            ))}
          </Swiper>
        ) : (
          <div className="empty-search">
            <Search size={25} />
            <strong>Chưa tìm thấy sản phẩm phù hợp</strong>
            <span>Thử một từ khóa khác hoặc chọn danh mục khác nhé.</span>
            <button className="button-text" onClick={clearFilters} type="button">Xóa bộ lọc</button>
          </div>
        )}
      </section>
      <section className="container newsletter-card">
        <div><span className="eyebrow">MẠCH KẾT NỐI</span><h2>Điều hay sẽ đến với bạn.</h2><p>Đăng ký để nhận tin mới về sản phẩm và ưu đãi.</p></div>
        <form onSubmit={(event) => event.preventDefault()}>
          <input aria-label="Email đăng ký nhận ưu đãi" placeholder="Nhập email của bạn" type="email" />
          <button className="button-primary" type="submit">Đăng ký <ArrowUpRight size={16} /></button>
        </form>
      </section>
    </div>
  )
}

export default HomePage
