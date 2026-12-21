import { useEffect, useState } from 'react'
import { Clock, Zap } from 'lucide-react'
import { Link } from 'react-router-dom'
import { fetchActiveFlashSales } from '../../services/flashSaleService'
import { calcDiscountPercent, formatVnd } from '../../utils/formatters'
import { formatCountdown } from '../../utils/flashSale'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import '../../styles/flashSale.css'

function FlashSaleProductCard({ item }) {
  const [imgSrc, setImgSrc] = useState(item.thumbnailUrl || PRODUCT_FALLBACK_SVG)
  const discount = calcDiscountPercent(item.salePrice, item.originalPrice)
  const remaining = Math.max(0, item.remainingQuantity ?? item.quantity - item.soldCount)
  const soldOut = item.quantity > 0 && remaining === 0
  const soldPercent = item.quantity > 0 ? Math.min(100, Math.round((item.soldCount / item.quantity) * 100)) : 0
  const targetUrl = item.productSlug
    ? `/products/${item.productSlug}?variant=${item.productVariantId}`
    : '/products'

  return (
    <Link className={`flash-sale-card ${soldOut ? 'is-sold-out' : ''}`} to={targetUrl}>
      <div className="flash-sale-card-media">
        {discount && <span className="flash-sale-card-badge">-{discount}%</span>}
        <img
          alt={item.variantName ? `${item.productName} - ${item.variantName}` : item.productName}
          loading="lazy"
          onError={() => setImgSrc(PRODUCT_FALLBACK_SVG)}
          src={imgSrc}
        />
      </div>
      <div className="flash-sale-card-body">
        <h3>{item.productName}</h3>
        {item.variantName && <span className="flash-sale-variant-label">{item.variantName}</span>}
        <div className="flash-sale-price-row">
          <strong>{formatVnd(item.salePrice)}</strong>
          {item.originalPrice > item.salePrice && <del>{formatVnd(item.originalPrice)}</del>}
        </div>
        <div className="flash-sale-stock">
          <div className="flash-sale-stock-bar" aria-hidden="true">
            <span style={{ width: `${Math.max(soldOut ? 100 : 8, soldPercent)}%` }} />
          </div>
          <div className="flash-sale-stock-text">
            <span>{soldOut ? 'Đã hết suất sale' : `Còn ${remaining} sản phẩm`}</span>
            <span>Đã bán {item.soldCount}/{item.quantity}</span>
          </div>
        </div>
      </div>
    </Link>
  )
}

function FlashSaleSection() {
  const [state, setState] = useState(null)
  const [selectedId, setSelectedId] = useState(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [nowMs, setNowMs] = useState(() => Date.now())

  useEffect(() => {
    const controller = new AbortController()
    fetchActiveFlashSales(controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) {
          setState(result)
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setState({ source: 'api', campaigns: [] })
        }
      })
    return () => controller.abort()
  }, [reloadKey])

  const campaigns = state?.campaigns ?? []
  const activeCampaign =
    campaigns.find((item) => item.id === selectedId) ?? campaigns[0] ?? null

  useEffect(() => {
    if (!activeCampaign) return
    const timer = window.setInterval(() => {
      const currentNow = Date.now()
      setNowMs(currentNow)
      if (new Date(activeCampaign.endsAt).getTime() <= currentNow) {
        window.clearInterval(timer)
        setReloadKey((value) => value + 1)
      }
    }, 1000)
    return () => window.clearInterval(timer)
  }, [activeCampaign])

  if (!activeCampaign || activeCampaign.items.length === 0) return null

  const countdown = formatCountdown(activeCampaign.endsAt, nowMs)
  if (countdown.expired) return null

  const pad = (n) => String(n).padStart(2, '0')

  return (
    <section className="container flash-sale-section" aria-label="Flash Sale đang diễn ra" id="flash-sale">
      <div className="flash-sale-header">
        <div className="flash-sale-title-group">
          <span className="flash-sale-kicker">
            <Zap size={14} fill="currentColor" aria-hidden="true" />
            Flash Sale
          </span>
          <h2>{activeCampaign.name}</h2>
          {state?.source === 'demo' && (
            <span className="flash-sale-demo-pill">Dữ liệu mẫu</span>
          )}
        </div>

        <div className="flash-sale-countdown-wrap">
          <Clock size={16} aria-hidden="true" />
          <span>Kết thúc sau</span>
          <div className="flash-sale-countdown" aria-live="off" aria-label={`Còn lại ${countdown.label}`}>
            {countdown.days > 0 && (
              <>
                <span className="flash-sale-time-box">
                  <strong>{countdown.days}</strong>
                  <small>Ngày</small>
                </span>
                <span className="flash-sale-time-sep" aria-hidden="true">:</span>
              </>
            )}
            <span className="flash-sale-time-box">
              <strong>{pad(countdown.hours)}</strong>
              <small>Giờ</small>
            </span>
            <span className="flash-sale-time-sep" aria-hidden="true">:</span>
            <span className="flash-sale-time-box">
              <strong>{pad(countdown.minutes)}</strong>
              <small>Phút</small>
            </span>
            <span className="flash-sale-time-sep" aria-hidden="true">:</span>
            <span className="flash-sale-time-box">
              <strong>{pad(countdown.seconds)}</strong>
              <small>Giây</small>
            </span>
          </div>
        </div>
      </div>

      {campaigns.length > 1 && (
        <div className="flash-sale-tabs" role="tablist" aria-label="Chọn đợt Flash Sale">
          {campaigns.map((campaign) => {
            const active = campaign.id === activeCampaign.id
            return (
              <button
                aria-selected={active}
                className={`flash-sale-tab ${active ? 'is-active' : ''}`}
                key={campaign.id}
                onClick={() => setSelectedId(campaign.id)}
                role="tab"
                type="button"
              >
                {campaign.name}
              </button>
            )
          })}
        </div>
      )}

      <div className="flash-sale-grid">
        {activeCampaign.items.map((item) => (
          <FlashSaleProductCard item={item} key={item.id ?? item.productVariantId} />
        ))}
      </div>
    </section>
  )
}

export default FlashSaleSection
