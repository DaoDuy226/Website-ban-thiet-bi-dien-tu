import { useEffect, useMemo, useRef, useState } from 'react'
import { CalendarClock, Clock, Zap } from 'lucide-react'
import { Link } from 'react-router-dom'
import { fetchActiveFlashSales } from '../../services/flashSaleService'
import { calcDiscountPercent, formatVnd } from '../../utils/formatters'
import { formatCountdown } from '../../utils/flashSale'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import '../../styles/flashSale.css'

function FlashSaleProductCard({ isUpcoming, item }) {
  const [failedSrc, setFailedSrc] = useState(null)
  const imgSrc =
    !item.imageUrl || failedSrc === item.imageUrl ? PRODUCT_FALLBACK_SVG : item.imageUrl
  const discount = item.discountPercent || calcDiscountPercent(item.salePrice, item.originalPrice)
  const remaining = Math.max(0, item.remaining)
  const soldOut = !isUpcoming && remaining === 0
  const soldPercent = item.quantity > 0 ? Math.min(100, Math.round((item.soldCount / item.quantity) * 100)) : 0
  const targetUrl = item.productSlug
    ? `/products/${item.productSlug}?variant=${item.variantId}`
    : '/products'

  return (
    <Link className={`flash-sale-card ${soldOut ? 'is-sold-out' : ''} ${isUpcoming ? 'is-upcoming' : ''}`} to={targetUrl}>
      <div className="flash-sale-card-media">
        {discount ? <span className={`flash-sale-card-badge ${isUpcoming ? 'is-upcoming' : ''}`}>-{discount}%</span> : null}
        {isUpcoming && <span className="flash-sale-status-chip">Sắp mở bán</span>}
        <img
          alt={item.variantName ? `${item.productName} - ${item.variantName}` : item.productName}
          loading="lazy"
          onError={() => setFailedSrc(item.imageUrl)}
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
            <span
              className={isUpcoming ? 'is-upcoming' : undefined}
              style={{ width: isUpcoming ? '100%' : `${Math.max(soldOut ? 100 : 8, soldPercent)}%` }}
            />
          </div>
          <div className="flash-sale-stock-text">
            {isUpcoming ? (
              <>
                <span>Sắp mở bán</span>
                <span>{item.quantity} suất</span>
              </>
            ) : (
              <>
                <span>{soldOut ? 'Đã hết suất' : `Còn ${remaining} suất`}</span>
                <span>Đã bán {item.soldCount}/{item.quantity}</span>
              </>
            )}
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
          setState({ serverTime: null, clockOffsetMs: 0, running: [], upcoming: [] })
        }
      })
    return () => controller.abort()
  }, [reloadKey])

  const allCampaigns = useMemo(() => {
    const running = (state?.running ?? []).map((campaign) => ({ ...campaign, phase: 'running' }))
    const upcoming = (state?.upcoming ?? []).map((campaign) => ({ ...campaign, phase: 'upcoming' }))
    return [...running, ...upcoming].filter((campaign) => campaign.items.length > 0)
  }, [state])

  const activeCampaign =
    allCampaigns.find((item) => item.id === selectedId) ?? allCampaigns[0] ?? null

  const activeTargetIso = activeCampaign
    ? activeCampaign.phase === 'upcoming'
      ? activeCampaign.startsAt
      : activeCampaign.endsAt
    : null
  const clockOffsetMs = state?.clockOffsetMs ?? 0
  const expiredRetryRef = useRef({ targetIso: null, count: 0, lastAt: 0 })

  useEffect(() => {
    if (!activeTargetIso) return undefined
    if (expiredRetryRef.current.targetIso !== activeTargetIso) {
      expiredRetryRef.current = { targetIso: activeTargetIso, count: 0, lastAt: 0 }
    }
    const timer = window.setInterval(() => {
      const currentNow = Date.now()
      setNowMs(currentNow)
      if (new Date(activeTargetIso).getTime() <= currentNow + clockOffsetMs) {
        const retryState = expiredRetryRef.current
        if (retryState.count >= 3) {
          window.clearInterval(timer)
          return
        }
        if (currentNow - retryState.lastAt >= 5000) {
          retryState.count += 1
          retryState.lastAt = currentNow
          window.clearInterval(timer)
          setReloadKey((value) => value + 1)
        }
      }
    }, 1000)
    return () => window.clearInterval(timer)
  }, [activeTargetIso, clockOffsetMs])

  if (!activeCampaign) return null

  const isUpcoming = activeCampaign.phase === 'upcoming'
  const syncedNow = nowMs + clockOffsetMs
  const countdown = formatCountdown(activeTargetIso, syncedNow)
  const pad = (n) => String(n).padStart(2, '0')

  return (
    <section
      aria-label={isUpcoming ? 'Flash Sale sắp diễn ra' : 'Flash Sale đang diễn ra'}
      className={`container flash-sale-section ${isUpcoming ? 'is-upcoming' : ''}`}
      id="flash-sale"
    >
      <div className="flash-sale-header">
        <div className="flash-sale-title-group">
          <span className={`flash-sale-kicker ${isUpcoming ? 'is-upcoming' : ''}`}>
            {isUpcoming ? (
              <CalendarClock size={14} aria-hidden="true" />
            ) : (
              <Zap size={14} fill="currentColor" aria-hidden="true" />
            )}
            {isUpcoming ? 'Sắp mở bán' : 'Flash Sale'}
          </span>
          <h2>{activeCampaign.name}</h2>
        </div>

        {!countdown.expired && (
          <div className="flash-sale-countdown-wrap">
            <Clock size={16} aria-hidden="true" />
            <span>{isUpcoming ? 'Bắt đầu sau' : 'Kết thúc sau'}</span>
            <div className="flash-sale-countdown" aria-label={`Còn lại ${countdown.label}`} aria-live="off">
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
        )}
      </div>

      {allCampaigns.length > 1 && (
        <div className="flash-sale-tabs" role="tablist" aria-label="Chọn đợt Flash Sale">
          {allCampaigns.map((campaign) => {
            const active = campaign.id === activeCampaign.id
            const tabUpcoming = campaign.phase === 'upcoming'
            return (
              <button
                aria-selected={active}
                className={`flash-sale-tab ${active ? 'is-active' : ''} ${tabUpcoming ? 'is-upcoming' : ''}`}
                key={campaign.id}
                onClick={() => setSelectedId(campaign.id)}
                role="tab"
                type="button"
              >
                <span>{campaign.name}</span>
                <small>{tabUpcoming ? 'Sắp diễn ra' : 'Đang diễn ra'}</small>
              </button>
            )
          })}
        </div>
      )}

      <div className="flash-sale-grid">
        {activeCampaign.items.map((item) => (
          <FlashSaleProductCard
            isUpcoming={isUpcoming}
            item={item}
            key={item.id ?? item.variantId}
          />
        ))}
      </div>
    </section>
  )
}

export default FlashSaleSection
