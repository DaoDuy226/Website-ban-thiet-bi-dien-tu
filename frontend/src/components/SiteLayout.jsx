import { useEffect, useRef, useState } from 'react'
import { animate } from 'animejs'
import { ToastContainer, toast } from 'react-toastify'
import 'react-toastify/dist/ReactToastify.css'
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
import { readCart, updateCart, writeCart } from '../data/cart'
import SmartSearchBox from './SmartSearchBox'
import ThemeToggleButton from './ThemeToggleButton'
import {
  getCompareItems,
  getWishlistItems,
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
  const [cartItems, setCartItems] = useState(readCart)
  const [menuOpen, setMenuOpen] = useState(false)
  const [wishlistCount, setWishlistCount] = useState(() => getWishlistItems().length)
  const [compareCount, setCompareCount] = useState(() => getCompareItems().length)
  const cartLink = useRef(null)
  const cartCount = cartItems.reduce((count, item) => count + item.quantity, 0)

  useEffect(() => {
    writeCart(cartItems)
  }, [cartItems])

  const changeCart = (action) => setCartItems((items) => updateCart(items, action))

  function addToCart(product, variant, image, options = {}) {
    if (!product && !variant) {
      return { added: false, addedCount: 0, atStockLimit: false }
    }
    const { quantity = 1, silent = false } = options
    const cartId = String(variant?.id ?? product.id)
    const action = { type: 'add', id: cartId, quantity }
    const beforeQty = cartItems.find((item) => item.id === cartId)?.quantity ?? 0
    const next = updateCart(cartItems, action)
    const afterQty = next.find((item) => item.id === cartId)?.quantity ?? 0
    const addedCount = Math.max(0, afterQty - beforeQty)

    if (next === cartItems || addedCount === 0) {
      if (!silent) {
        toast.warn(
          <span>
            {product?.name ?? 'Sản phẩm'} đã đạt giới hạn tồn kho trong giỏ hàng.{' '}
            <Link to="/cart">Xem giỏ hàng</Link>
          </span>,
          { role: 'status', toastId: `stock-${cartId}` },
        )
      }
      return { added: false, addedCount: 0, atStockLimit: true }
    }

    changeCart(action)
    animateCartAddition(image, cartLink.current)
    if (!silent) {
      const label = variant?.name ? `${product.name} (${variant.name})` : product.name
      const prefix = addedCount > 1 ? `${addedCount} × ` : ''
      toast.success(
        <span>
          Đã thêm {prefix}
          {label} vào giỏ hàng. <Link to="/cart">Xem giỏ hàng</Link>
        </span>,
        {
          role: 'status',
          toastId: `cart-${cartId}`,
        },
      )
    }
    return { added: true, addedCount, atStockLimit: false }
  }

  function addManyToCart(entries) {
    if (!Array.isArray(entries) || entries.length === 0) {
      return { addedItems: 0, totalAdded: 0, skippedStock: 0 }
    }

    let next = cartItems
    let addedItems = 0
    let totalAdded = 0
    let skippedStock = 0

    for (const entry of entries) {
      const cartId = String(entry.variant?.id ?? entry.product?.id ?? '')
      if (!cartId) continue
      const beforeQty = next.find((item) => item.id === cartId)?.quantity ?? 0
      const updated = updateCart(next, {
        type: 'add',
        id: cartId,
        quantity: entry.quantity ?? 1,
      })
      const afterQty = updated.find((item) => item.id === cartId)?.quantity ?? 0
      const diff = Math.max(0, afterQty - beforeQty)
      if (diff > 0) {
        next = updated
        addedItems += 1
        totalAdded += diff
      } else {
        skippedStock += 1
      }
    }

    if (totalAdded > 0) {
      setCartItems(next)
      toast.success(
        <span>
          Đã thêm {addedItems} sản phẩm vào giỏ hàng. <Link to="/cart">Xem giỏ hàng</Link>
        </span>,
        { role: 'status', toastId: 'cart-bulk-add' },
      )
    } else if (skippedStock > 0) {
      toast.warn(
        <span>
          Các sản phẩm đã đạt giới hạn tồn kho trong giỏ hàng.{' '}
          <Link to="/cart">Xem giỏ hàng</Link>
        </span>,
        { role: 'status', toastId: 'cart-bulk-limit' },
      )
    }

    return { addedItems, totalAdded, skippedStock }
  }

  const cart = {
    cartItems,
    cartCount,
    addToCart,
    addManyToCart,
    changeQuantity: (id, delta) => changeCart({ type: 'adjust', id, delta }),
    removeFromCart: (id) => changeCart({ type: 'remove', id }),
    clearCart: () => setCartItems([]),
  }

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
          <Link className="brand" to="/" aria-label="Shop Điện Tử Se347.R13 — trang chủ">
            <span className="brand-mark">S</span>
            <span>Shop Điện Tử Se347.R13</span>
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
        <Outlet context={cart} />
      </main>
      <ToastContainer autoClose={5000} limit={3} position="bottom-right" />
      <footer className="site-footer">
        <div className="container footer-grid">
          <div className="footer-brand">
            <Link className="brand brand-light" to="/">
              <span className="brand-mark">S</span>
              <span>Shop Điện Tử Se347.R13</span>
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
            <Link to="/admin/dashboard">Quản trị đơn hàng</Link>
          </div>
          <div>
            <h2>Hỗ trợ</h2>
            <Link to="/orders">Đơn hàng của tôi</Link>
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
          <span>© 2026 Shop Điện Tử Se347.R13. Thiết kế cho trải nghiệm kết nối tốt hơn.</span>
          <span>Chính sách bảo hành&nbsp; · &nbsp;Điều khoản sử dụng</span>
        </div>
      </footer>
    </>
  )
}

export default SiteLayout
