import { useRef, useState } from 'react'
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
} from 'lucide-react'
import { Link, useOutletContext, useSearchParams } from 'react-router-dom'
import { categories, sampleProducts } from '../data/products'

const formatPrice = (price) => `${price.toLocaleString('vi-VN')}₫`

function ProductCard({ onAdd, product }) {
  const [saved, setSaved] = useState(false)
  const imageRef = useRef(null)
  const { cartItems } = useOutletContext()
  const atStockLimit = cartItems.some(({ id, quantity }) => id === product.id && quantity >= product.stock)

  return (
    <article className="product-card">
      <div className="product-image-wrap">
        <img alt={product.name} className="product-image" loading="lazy" ref={imageRef} src={product.image} />
        <span className="product-badge">{product.badge}</span>
        <button
          aria-label={saved ? 'Bỏ yêu thích' : 'Thêm vào yêu thích'}
          aria-pressed={saved}
          className={`save-button ${saved ? 'is-saved' : ''}`}
          onClick={() => setSaved(!saved)}
          type="button"
        >
          <Heart fill={saved ? 'currentColor' : 'none'} size={18} />
        </button>
      </div>
      <div className="product-info">
        <span className="product-category">{product.category}</span>
        <h3>{product.name}</h3>
        <div className="product-rating">
          <Star fill="currentColor" size={14} />
          <strong>{product.rating}</strong>
          <span>({product.reviews} đánh giá)</span>
        </div>
        <div className="product-price-row">
          <div>
            <strong className="product-price">{formatPrice(product.price)}</strong>
            <del>{formatPrice(product.originalPrice)}</del>
          </div>
          <button
            aria-label={`Thêm ${product.name} vào giỏ`}
            className="add-to-cart"
            disabled={atStockLimit}
            onClick={() => onAdd(product, imageRef.current)}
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

  function clearFilters() {
    setActiveCategory('Tất cả')
    if (searchParams.has('q')) {
      const nextParams = new URLSearchParams(searchParams)
      nextParams.delete('q')
      setSearchParams(nextParams)
    }
  }
  const { addToCart } = useOutletContext()
  const query = searchParams.get('q')?.toLocaleLowerCase('vi') ?? ''
  const products = sampleProducts.filter((product) => {
    const matchesCategory = activeCategory === 'Tất cả' || product.category === activeCategory
    const matchesQuery =
      !query ||
      `${product.name} ${product.category}`.toLocaleLowerCase('vi').includes(query)
    return matchesCategory && matchesQuery
  })

  return (
    <div className="home-page">
      <section className="container hero-section">
        <div className="hero-copy">
          <span className="eyebrow"><Sparkles size={15} /> CHẠM VÀO ĐIỀU MỚI</span>
          <h1>Công nghệ<br />kết nối <span>cảm hứng.</span></h1>
          <p>Khám phá thiết bị chính hãng, chọn điều phù hợp và bắt đầu ngày mới theo cách của bạn.</p>
          <div className="hero-actions">
            <a className="button-primary" href="#featured">Khám phá ngay <ArrowUpRight size={17} /></a>
            <a className="button-text" href="#categories">Xem danh mục <ChevronRight size={17} /></a>
          </div>
          <div className="hero-proof">
            <div className="proof-avatars" aria-hidden="true"><span>H</span><span>M</span><span>T</span></div>
            <div><strong>4.9/5</strong><span>từ hơn 2.000 khách hàng</span></div>
          </div>
        </div>
        <div className="hero-art">
          <div className="hero-glow" />
          <div className="hero-ring hero-ring-one" />
          <div className="hero-ring hero-ring-two" />
          <img
            alt="Điện thoại thông minh với thiết kế hiện đại"
            className="hero-device"
            src="https://images.unsplash.com/photo-1605236453806-6ff36851218e?auto=format&fit=crop&w=1000&q=90"
          />
          <div className="hero-float-card">
            <span className="float-icon"><Check size={16} /></span>
            <div><strong>Chính hãng 100%</strong><span>An tâm trên mọi kết nối</span></div>
          </div>
          <span className="hero-art-caption">MACH / 2026</span>
        </div>
        <div className="hero-index"><span>01</span><span className="index-line" /><span>03</span></div>
      </section>

      <section className="container assurance-strip" aria-label="Cam kết dịch vụ">
        <div><span className="assurance-icon"><Truck size={20} /></span><span><strong>Giao hàng nhanh</strong><small>Miễn phí từ 500K</small></span></div>
        <div><span className="assurance-icon"><ShieldCheck size={20} /></span><span><strong>Bảo hành chính hãng</strong><small>An tâm sử dụng</small></span></div>
        <div><span className="assurance-icon"><Check size={20} /></span><span><strong>Đổi trả dễ dàng</strong><small>Trong vòng 30 ngày</small></span></div>
        <div><span className="assurance-icon"><Sparkles size={20} /></span><span><strong>Thanh toán linh hoạt</strong><small>Trả góp 0% lãi suất</small></span></div>
      </section>

      <section className="container category-section" id="categories">
        <div className="section-heading">
          <div><span className="eyebrow">MỞ RỘNG THẾ GIỚI CỦA BẠN</span><h2>Chọn danh mục</h2></div>
          <a className="button-text" href="#featured">Tất cả sản phẩm <ChevronRight size={17} /></a>
        </div>
        <div className="category-grid">
          {categories.map((category, index) => (
            <button
              className={`category-card category-tone-${index + 1}`}
              key={category.label}
              onClick={() => {
                setActiveCategory(category.label)
                document.getElementById('featured')?.scrollIntoView({ behavior: 'smooth' })
              }}
              type="button"
            >
              <span className="category-icon">{category.icon}</span>
              <span className="category-copy"><strong>{category.label}</strong><small>{category.note}</small></span>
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

      <section className="container featured-section" id="featured">
        <div className="section-heading featured-heading">
          <div><span className="eyebrow">TUYỂN CHỌN CHO BẠN</span><h2>{query ? `Kết quả cho “${searchParams.get('q')}”` : 'Được yêu thích nhất'}</h2></div>
          <Link className="button-text" to="/admin/products">Dành cho quản trị <ChevronRight size={17} /></Link>
        </div>
        <div className="category-filters" aria-label="Lọc theo danh mục">
          {['Tất cả', ...categories.map(({ label }) => label)].map((category) => (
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
        {products.length ? (
          <div className="product-grid">
            {products.map((product) => <ProductCard key={product.id} onAdd={addToCart} product={product} />)}
          </div>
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
