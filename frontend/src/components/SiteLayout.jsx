import { useEffect, useState } from 'react'
import {
  ArrowRight,
  Headphones,
  Heart,
  Menu,
  ShoppingBag,
  UserRound,
  X,
} from 'lucide-react'
import { Link, NavLink, Outlet } from 'react-router-dom'
import SmartSearchBox from './SmartSearchBox'
import {
  getCompareItems,
  getWishlistItems,
  STORAGE_SYNC_EVENT,
} from '../utils/productStorage'
import '../styles/productPages.css'

function SiteLayout() {
  const [cartCount, setCartCount] = useState(0)
  const [menuOpen, setMenuOpen] = useState(false)
  const [wishlistCount, setWishlistCount] = useState(() => getWishlistItems().length)
  const [compareCount, setCompareCount] = useState(() => getCompareItems().length)

  useEffect(() => {
    function syncCounts() {
      setWishlistCount(getWishlistItems().length)
      setCompareCount(getCompareItems().length)
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncCounts)
    return () => window.removeEventListener(STORAGE_SYNC_EVENT, syncCounts)
  }, [])

  return (
    <>
      <div className="topline">
        <div className="container topline-inner">
          <span>Giao hàng miễn phí cho đơn từ 500.000₫</span>
          <a href="tel:19001234"><Headphones size={14} /> 1900 1234</a>
        </div>
      </div>
      <header className="site-header">
        <div className="container header-main">
          <button
            aria-label={menuOpen ? 'Đóng menu' : 'Mở menu'}
            className="icon-button mobile-menu-button"
            onClick={() => setMenuOpen(!menuOpen)}
            type="button"
          >
            {menuOpen ? <X size={21} /> : <Menu size={21} />}
          </button>
          <Link className="brand" to="/" aria-label="Mạch — trang chủ">
            <span className="brand-mark">m</span>
            <span>mạch<span className="brand-period">.</span></span>
          </Link>
          <SmartSearchBox onNavigateDone={() => setMenuOpen(false)} />
          <div className="header-actions">
            <Link aria-label={`Sản phẩm yêu thích, ${wishlistCount} sản phẩm`} className="header-action" to="/wishlist">
              <Heart size={20} />
              {wishlistCount > 0 && <span className="header-badge-pill">{wishlistCount}</span>}
              <span className="action-label">Yêu thích</span>
            </Link>
            <Link aria-label="Tài khoản" className="header-action" to="/login">
              <UserRound size={20} />
              <span className="action-label">Tài khoản</span>
            </Link>
            <button
              aria-label={`Giỏ hàng, ${cartCount} sản phẩm`}
              className="header-action cart-action"
              onClick={() => window.alert('Giỏ hàng sẽ được kết nối khi API mua hàng sẵn sàng.')}
              type="button"
            >
              <ShoppingBag size={20} />
              <span className="cart-count">{cartCount}</span>
              <span className="action-label">Giỏ hàng</span>
            </button>
          </div>
        </div>
        <div className={`nav-wrap ${menuOpen ? 'nav-open' : ''}`}>
          <nav aria-label="Điều hướng chính" className="container main-nav">
            <NavLink onClick={() => setMenuOpen(false)} to="/">Trang chủ</NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/products">Danh mục sản phẩm</NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/compare">
              So sánh{compareCount > 0 && <span className="nav-inline-count">{compareCount}</span>}
            </NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/wishlist">
              Yêu thích{wishlistCount > 0 && <span className="nav-inline-count">{wishlistCount}</span>}
            </NavLink>
            <a href="/#deals" onClick={() => setMenuOpen(false)}>Ưu đãi hôm nay</a>
            <Link onClick={() => setMenuOpen(false)} to="/admin/products">Quản trị</Link>
            <span className="nav-promo"><ArrowRight size={14} /> Mở hộp công nghệ mới</span>
          </nav>
        </div>
      </header>
      <main>
        <Outlet context={{ addToCart: () => setCartCount((count) => count + 1) }} />
      </main>
      <footer className="site-footer">
        <div className="container footer-grid">
          <div className="footer-brand">
            <Link className="brand brand-light" to="/">
              <span className="brand-mark">m</span>
              <span>mạch<span className="brand-period">.</span></span>
            </Link>
            <p>Công nghệ tốt, kết nối mọi điều bạn yêu.</p>
            <span className="footer-note">Đồ án Website bán thiết bị điện tử</span>
          </div>
          <div>
            <h2>Khám phá</h2>
            <Link to="/products">Điện thoại &amp; Laptop</Link>
            <Link to="/compare">So sánh sản phẩm</Link>
            <Link to="/wishlist">Sản phẩm yêu thích</Link>
            <Link to="/admin/products">Quản trị sản phẩm</Link>
          </div>
          <div>
            <h2>Hỗ trợ</h2>
            <a href="tel:19001234">Hotline: 1900 1234</a>
            <a href="mailto:hello@mach.vn">hello@mach.vn</a>
            <span>Hỗ trợ mỗi ngày · 8:00–22:00</span>
          </div>
          <div className="footer-subscribe">
            <h2>Luôn cập nhật</h2>
            <p>Nhận tin về sản phẩm và ưu đãi mới nhất.</p>
            <form onSubmit={(event) => event.preventDefault()}>
              <input aria-label="Email nhận tin" placeholder="Email của bạn" type="email" />
              <button aria-label="Đăng ký nhận tin" type="submit"><ArrowRight size={17} /></button>
            </form>
          </div>
        </div>
        <div className="container footer-bottom">
          <span>© 2026 Mạch. Thiết kế cho trải nghiệm kết nối tốt hơn.</span>
          <span>Chính sách bảo hành&nbsp; · &nbsp;Điều khoản sử dụng</span>
        </div>
      </footer>
    </>
  )
}

export default SiteLayout
