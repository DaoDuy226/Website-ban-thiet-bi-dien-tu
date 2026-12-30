import { ArrowLeft, ChevronRight, Minus, Package, Plus, ShoppingBag, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { useAccessToken } from '../api/client'
import './CartPage.css'

const formatMoney = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' })

function CartItem({ item, busy, onQuantityChange, onRemove }) {
  const [failedImage, setFailedImage] = useState(null)
  const { id, name, image, variant, price, quantity, stock } = item
  const atLimit = quantity >= stock

  return (
    <li className="cart-item">
      <div className="cart-item-photo" aria-hidden="true">
        {!image || failedImage === image ? <Package size={28} /> : <img alt="" src={image} onError={() => setFailedImage(image)} />}
      </div>
      <div className="cart-item-details">
        <h3>{name}</h3>
        <p>{variant}</p>
        <span className="cart-stock">{atLimit ? `Tối đa ${stock} sản phẩm` : 'Còn hàng'}</span>
      </div>
      <div className="cart-item-controls">
        <strong className="cart-item-price">{formatMoney.format(price)}</strong>
        <div className="cart-quantity" role="group" aria-label={`Số lượng ${name}`}>
          <button type="button" aria-label={`Giảm số lượng ${name}`} disabled={busy || quantity <= 1} onClick={() => onQuantityChange(id, -1)}>
            <Minus size={16} />
          </button>
          <span>{quantity}</span>
          <button type="button" aria-label={`Tăng số lượng ${name}`} disabled={busy || atLimit} onClick={() => onQuantityChange(id, 1)}>
            <Plus size={16} />
          </button>
        </div>
        {quantity > 1 && <span className="cart-line-total">Thành tiền {formatMoney.format(price * quantity)}</span>}
        <button type="button" className="cart-remove" disabled={busy} aria-label={`Xóa ${name} khỏi giỏ`} onClick={() => onRemove(id)}>
          <Trash2 size={15} /> Xóa
        </button>
      </div>
    </li>
  )
}

function CartPage() {
  const token = useAccessToken()
  const { cartItems, cartCount, cartLoading, cartBusy, cartError, refreshCart, changeQuantity, removeFromCart } = useOutletContext()
  const subtotal = cartItems.reduce((total, { price, quantity }) => total + price * quantity, 0)

  return (
    <div className="cart-page">
      <div className="container">
        <nav className="cart-breadcrumb" aria-label="Đường dẫn">
          <Link to="/">Trang chủ</Link><ChevronRight size={14} aria-hidden="true" />
          <span aria-current="page">Giỏ hàng</span>
        </nav>
        <h1>Giỏ hàng</h1>
        <p className="cart-intro">Kiểm tra sản phẩm và số lượng trước khi đặt hàng.</p>

        {cartError && <div role="alert"><p>{cartError}</p><button type="button" className="button-secondary" disabled={cartBusy} onClick={refreshCart}>Tải lại giỏ hàng</button></div>}
        {!token ? (
          <Link className="button-primary" to="/login">Đăng nhập để xem giỏ hàng</Link>
        ) : cartLoading ? <p role="status">Đang tải giỏ hàng…</p> : cartItems.length ? (
          <>
            <ol className="cart-steps" aria-label="Tiến trình đặt hàng">
              <li aria-current="step"><span aria-hidden="true">1</span> Giỏ hàng</li>
              <li><span aria-hidden="true">2</span> Thanh toán</li>
              <li><span aria-hidden="true">3</span> Xác nhận</li>
            </ol>
            <div className="cart-grid">
              <section className="cart-card" aria-labelledby="cart-products-heading">
                <div className="cart-section-heading">
                  <h2 id="cart-products-heading">Sản phẩm trong giỏ</h2>
                  <span aria-live="polite">{cartCount} sản phẩm</span>
                </div>
                <ul className="cart-items">
                  {cartItems.map((item) => (
                    <CartItem busy={cartBusy} item={item} key={item.id} onQuantityChange={changeQuantity} onRemove={removeFromCart} />
                  ))}
                </ul>
              </section>
              <aside className="cart-card cart-summary" aria-labelledby="cart-summary-heading">
                <h2 id="cart-summary-heading">Tóm tắt đơn hàng</h2>
                <dl>
                  <div><dt>Tạm tính</dt><dd>{formatMoney.format(subtotal)}</dd></div>
                  <div><dt>Giảm giá</dt><dd>{formatMoney.format(0)}</dd></div>
                  <div className="cart-summary-total"><dt>Tạm tính đơn</dt><dd aria-live="polite">{formatMoney.format(subtotal)}</dd></div>
                </dl>
                <Link className="button-primary cart-checkout" to="/checkout">Tiến hành đặt hàng</Link>
                <p>Phí giao hàng sẽ được tính ở bước thanh toán.</p>
              </aside>
            </div>
            <Link className="cart-continue" to="/"><ArrowLeft size={16} /> Tiếp tục mua sắm</Link>
          </>
        ) : !cartError && (
          <section className="cart-card cart-empty" aria-labelledby="cart-empty-heading">
            <div className="cart-empty-icon"><ShoppingBag aria-hidden="true" size={29} /></div>
            <h2 id="cart-empty-heading">Giỏ hàng đang trống</h2>
            <p aria-live="polite">Chọn thiết bị bạn cần rồi thêm vào giỏ để đặt hàng.</p>
            <Link className="button-primary" to="/">Tiếp tục mua sắm</Link>
          </section>
        )}
      </div>
    </div>
  )
}

export default CartPage
