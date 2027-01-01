import { useEffect, useRef, useState } from 'react'
import { animate } from 'animejs'
import { ToastContainer, toast } from 'react-toastify'
import 'react-toastify/dist/ReactToastify.css'
import {
  ArrowRight,
  Gift,
  Headphones,
  Heart,
  Menu,
  ShoppingBag,
  UserRound,
  X,
} from 'lucide-react'
import { Link, NavLink, Outlet, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import StoreChat from './StoreChat'
import LuckyWheelModal from './loyalty/LuckyWheelModal'
import { getAccessToken, useAccessToken } from '../api/client'
import { useStoreCart } from '../services/storeCart'
import { useStoreWishlist } from '../services/storeWishlist'
import SmartSearchBox from './SmartSearchBox'
import ThemeToggleButton from './ThemeToggleButton'
import {
  getCompareItems,
  STORAGE_SYNC_EVENT,
} from '../utils/productStorage'
import '../styles/productPages.css'

function animateCartAddition(image, cartLink) {
  if (!image?.complete || !image.naturalWidth || !cartLink ||
    window.matchMedia('(prefers-reduced-motion: reduce)').matches) return

  const source = image.getBoundingClientRect()
  const target = cartLink.getBoundingClientRect()
  if (!source.width || !target.width) return

  const clone = document.createElement('img')
  clone.src = image.currentSrc || image.src
  clone.alt = ''
  clone.setAttribute('aria-hidden', 'true')
  clone.className = 'cart-flight-image'
  const size = Math.min(source.width, source.height, 80)
  const x = source.left + source.width / 2
  const y = source.top + source.height / 2
  Object.assign(clone.style, {
    left: `${x - size / 2}px`,
    top: `${y - size / 2}px`,
    width: `${size}px`,
    height: `${size}px`,
  })
  document.body.append(clone)
  animate(clone, {
    x: target.left + target.width / 2 - x,
    y: Math.max(-size, target.top + target.height / 2) - y,
    scale: 0.22,
    opacity: 0.25,
    duration: 520,
    ease: 'inOutQuad',
    onComplete: () => clone.remove(),
  })
}

function SiteLayout() {
  const [menuOpen, setMenuOpen] = useState(false)
  const menuButton = useRef(null)
  const [compareCount, setCompareCount] = useState(() => getCompareItems().length)
  const cartLink = useRef(null)
  const cartActionRef = useRef(false)
  const navigate = useNavigate()
  const location = useLocation()
  const [search, setSearch] = useSearchParams()
  const token = useAccessToken()
  const wishlist = useStoreWishlist(navigate)
  const wishlistCount = wishlist.entries.length
  const isAdmin = wishlist.roles.includes('Admin')
  const isMarketing = wishlist.roles.includes('Marketing')
  const cart = useStoreCart(navigate)
  const { cartCount } = cart
  const canOpenWheel = !token || wishlist.roles.includes('Customer')
  const wheelOpen = Boolean(token && canOpenWheel && search.get('wheel') === '1')

  function toggleWheel(open) {
    if (open && !token) {
      navigate('/login', { state: { loyaltyReturnTo: '/account?wheel=1' } })
      return
    }
    const params = new URLSearchParams(search)
    if (open) params.set('wheel', '1')
    else params.delete('wheel')
    setSearch(params, { replace: !open, state: location.state })
  }

  async function addToCart(product, variant, image, options = {}) {
    const { quantity = 1, silent = false } = options
    if (!variant?.id || cartActionRef.current || cart.cartBusy) return false

    cartActionRef.current = true
    try {
      if (!(await cart.addVariant(variant.id, quantity))) return false

      animateCartAddition(image, cartLink.current)
      if (!silent) {
        const label = variant?.name ? `${product.name} (${variant.name})` : product.name
        const prefix = quantity > 1 ? `${quantity} × ` : ''
        toast.success(
          <span>
            Đã thêm {prefix}
            {label} vào giỏ hàng. <Link to="/cart">Xem giỏ hàng</Link>
          </span>,
          {
            role: 'status',
            toastId: `cart-${variant.id}`,
          },
        )
      }
      return true
    } finally {
      cartActionRef.current = false
    }
  }

  async function addManyToCart(entries) {
    if (!Array.isArray(entries) || entries.length === 0 || cartActionRef.current || cart.cartBusy) {
      return { addedItems: 0, failedItems: 0 }
    }

    cartActionRef.current = true
    try {
      let addedItems = 0
      let failedItems = 0
      for (const entry of entries) {
        const variantId = entry.variant?.id
        if (!variantId) {
          failedItems += 1
          continue
        }
        const ok = await cart.addVariant(variantId, entry.quantity ?? 1)
        if (!ok) {
          if (!getAccessToken()) {
            return { addedItems, failedItems: entries.length - addedItems }
          }
          failedItems += 1
          continue
        }
        addedItems += 1
      }

      if (addedItems > 0) {
        toast.success(
          <span>
            Đã thêm {addedItems} sản phẩm vào giỏ hàng. <Link to="/cart">Xem giỏ hàng</Link>
          </span>,
          { role: 'status', toastId: 'cart-bulk-add' },
        )
      }
      if (addedItems > 0 && failedItems > 0) {
        toast.warn(`Có ${failedItems} sản phẩm chưa thể thêm do hết hàng hoặc không khả dụng.`, {
          toastId: 'cart-bulk-partial',
        })
      }
      return { addedItems, failedItems }
    } finally {
      cartActionRef.current = false
    }
  }

  useEffect(() => {
    if (!menuOpen) return undefined
    function handleEscape(event) {
      if (event.key !== 'Escape' || event.defaultPrevented || document.querySelector('[aria-modal="true"]')) return
      setMenuOpen(false)
      menuButton.current?.focus()
    }
    window.addEventListener('keydown', handleEscape)
    return () => window.removeEventListener('keydown', handleEscape)
  }, [menuOpen])

  useEffect(() => {
    function syncCounts() {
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
            aria-expanded={menuOpen}
            aria-controls="storefront-navigation"
            ref={menuButton}
            className="icon-button mobile-menu-button"
            onClick={() => setMenuOpen(!menuOpen)}
            type="button"
          >
            {menuOpen ? <X size={21} /> : <Menu size={21} />}
          </button>
          <Link className="brand" to="/" aria-label="Shop Điện Tử SE347.R13 — trang chủ">
            <span className="brand-mark">S</span>
            <span>Shop Điện Tử SE347.R13</span>
          </Link>
          <SmartSearchBox onNavigateDone={() => setMenuOpen(false)} />
          <div className="header-actions">
            <Link aria-label={`Sản phẩm yêu thích, ${wishlistCount} sản phẩm`} className="header-action" to="/wishlist">
              <Heart size={20} />
              {wishlistCount > 0 && <span className="header-badge-pill">{wishlistCount}</span>}
              <span className="action-label">Yêu thích</span>
            </Link>
            <Link aria-label="Tài khoản" className="header-action" to="/account">
              <UserRound size={20} />
              <span className="action-label">Tài khoản</span>
            </Link>
            <ThemeToggleButton />
            <NavLink
              aria-label={`Giỏ hàng, ${cartCount} sản phẩm`}
              className="header-action cart-action"
              ref={cartLink}
              to="/cart"
            >
              <ShoppingBag size={20} />
              <span className="cart-count">{cartCount}</span>
              <span className="action-label">Giỏ hàng</span>
            </NavLink>
          </div>
        </div>
        <div id="storefront-navigation" className={`nav-wrap ${menuOpen ? 'nav-open' : ''}`}>
          <nav aria-label="Điều hướng chính" className="container main-nav">
            <NavLink onClick={() => setMenuOpen(false)} to="/">Trang chủ</NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/products">Danh mục sản phẩm</NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/compare">
              So sánh{compareCount > 0 && <span className="nav-inline-count">{compareCount}</span>}
            </NavLink>
            <NavLink onClick={() => setMenuOpen(false)} to="/wishlist">
              Yêu thích{wishlistCount > 0 && <span className="nav-inline-count">{wishlistCount}</span>}
            </NavLink>
            <Link to="/#deals" onClick={() => setMenuOpen(false)}>Ưu đãi hôm nay</Link>
            {canOpenWheel && (
              <button type="button" className="loyalty-nav-button" onClick={() => { setMenuOpen(false); toggleWheel(true) }}>
                <Gift size={16} aria-hidden="true" /> Vòng quay voucher
              </button>
            )}
            {(isAdmin || isMarketing) && <Link onClick={() => setMenuOpen(false)} to={isAdmin ? '/admin/dashboard' : '/admin/promotions'}>Quản trị</Link>}
            <span className="nav-promo"><ArrowRight size={14} /> Mở hộp công nghệ mới</span>
          </nav>
        </div>
      </header>
      <main>
        <Outlet context={{ ...cart, addToCart, addManyToCart, wishlist }} />
      </main>
      <StoreChat />
      {wheelOpen && <LuckyWheelModal key={token} onClose={() => toggleWheel(false)} />}
      <ToastContainer autoClose={5000} limit={3} position="top-left" className="storefront-toasts" />
      <footer className="site-footer">
        <div className="container footer-grid">
          <div className="footer-brand">
            <Link className="brand brand-light" to="/">
              <span className="brand-mark">S</span>
              <span>Shop Điện Tử SE347.R13</span>
            </Link>
            <p>Công nghệ tốt, kết nối mọi điều bạn yêu.</p>
            <span className="footer-note">Đồ án Website bán thiết bị điện tử</span>
          </div>
          <div>
            <h2>Khám phá</h2>
            <Link to="/products">Điện thoại &amp; Laptop</Link>
            <Link to="/compare">So sánh sản phẩm</Link>
            <Link to="/wishlist">Sản phẩm yêu thích</Link>
            {isAdmin && <Link to="/admin/products">Quản trị sản phẩm</Link>}
            {isAdmin && <Link to="/admin/orders">Quản trị đơn hàng</Link>}
          </div>
          <div>
            <h2>Hỗ trợ</h2>
            <Link to="/orders">Đơn hàng của tôi</Link>
            <a href="tel:19001234">Hotline: 1900 1234</a>
            <a href="mailto:hello@mach.vn">hello@mach.vn</a>
            <span>Hỗ trợ mỗi ngày · 8:00–22:00</span>
          </div>
        </div>
        <div className="container footer-bottom">
          <span>© 2026 Shop Điện Tử SE347.R13. Thiết kế cho trải nghiệm kết nối tốt hơn.</span>
          <span>Chính sách bảo hành&nbsp; · &nbsp;Điều khoản sử dụng</span>
        </div>
      </footer>
    </>
  )
}

export default SiteLayout
