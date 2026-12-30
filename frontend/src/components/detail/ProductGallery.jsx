import { useEffect, useRef, useState } from 'react'
import { useDialogFocus } from '../useDialogFocus'
import { Box, ChevronLeft, ChevronRight, Expand, Image as ImageIcon, ShieldCheck, X } from 'lucide-react'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import Product3DViewer from './Product3DViewer'

function ProductGallery({
  authenticityLabel = 'CHÍNH HÃNG 100%',
  badge,
  colorHex,
  discountPercent,
  gallery,
  mainImageRef,
  productName,
}) {
  const [activeIndex, setActiveIndex] = useState(0)
  const [showViewer, setShowViewer] = useState(false)
  const [lightboxOpen, setLightboxOpen] = useState(false)
  const dialogRef = useRef(null)
  useDialogFocus(dialogRef, lightboxOpen)
  const [zoomOrigin, setZoomOrigin] = useState({ x: 50, y: 50, active: false })
  const [failedIds, setFailedIds] = useState(() => new Set())

  const safeIndex = gallery.length > 0 ? Math.min(activeIndex, gallery.length - 1) : 0
  const current = gallery[safeIndex] || {
    id: 'fallback',
    url: PRODUCT_FALLBACK_SVG,
    caption: productName,
  }

  useEffect(() => {
    if (!lightboxOpen) return undefined
    function handleKeyDown(event) {
      if (event.key === 'Escape') {
        setLightboxOpen(false)
      } else if (event.key === 'ArrowLeft' && gallery.length > 1) {
        setActiveIndex((prev) => (prev - 1 + gallery.length) % gallery.length)
      } else if (event.key === 'ArrowRight' && gallery.length > 1) {
        setActiveIndex((prev) => (prev + 1) % gallery.length)
      }
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [gallery.length, lightboxOpen])

  function resolveUrl(item) {
    return failedIds.has(item.id) ? PRODUCT_FALLBACK_SVG : item.url
  }

  function markFailed(id) {
    setFailedIds((prev) => {
      if (prev.has(id)) return prev
      const next = new Set(prev)
      next.add(id)
      return next
    })
  }

  function handleMouseMove(event) {
    const rect = event.currentTarget.getBoundingClientRect()
    const x = Math.min(100, Math.max(0, ((event.clientX - rect.left) / rect.width) * 100))
    const y = Math.min(100, Math.max(0, ((event.clientY - rect.top) / rect.height) * 100))
    setZoomOrigin({ x, y, active: true })
  }

  function stepImage(delta) {
    if (gallery.length <= 1) return
    setActiveIndex((prev) => (prev + delta + gallery.length) % gallery.length)
  }

  return (
    <div className="detail-gallery-col">
      <div className="gallery-mode-switch" role="group" aria-label="Chế độ xem sản phẩm">
        <button
          aria-pressed={!showViewer}
          className={`gallery-mode-btn ${!showViewer ? 'is-active' : ''}`}
          onClick={() => setShowViewer(false)}
          type="button"
        >
          <ImageIcon size={15} aria-hidden="true" />
          <span>Ảnh thường</span>
        </button>
        <button
          aria-pressed={showViewer}
          className={`gallery-mode-btn ${showViewer ? 'is-active' : ''}`}
          onClick={() => setShowViewer(true)}
          type="button"
        >
          <Box size={15} aria-hidden="true" />
          <span>Xem 3D &amp; 360°</span>
        </button>
      </div>
      {showViewer ? (
        <Product3DViewer images={gallery} colorHex={colorHex} imageRef={mainImageRef} productName={productName} />
      ) : (
      <>
      <div
        className="detail-gallery-stage"
        onMouseLeave={() => setZoomOrigin((prev) => ({ ...prev, active: false }))}
        onMouseMove={handleMouseMove}
      >
        <div className="detail-gallery-top-bar">
          <span className="detail-auth-pill">
            <ShieldCheck size={13} />
            {authenticityLabel}
          </span>
          <div className="detail-gallery-badges">
            {discountPercent && <span className="badge-discount">-{discountPercent}%</span>}
            {badge && <span className="badge-promo">{badge}</span>}
          </div>
        </div>

        <img
          alt={current.caption || productName}
          className={`detail-gallery-main-img ${zoomOrigin.active ? 'is-zoomed' : ''}`}
          onClick={() => setLightboxOpen(true)}
          onError={() => markFailed(current.id)}
          ref={mainImageRef}
          src={resolveUrl(current)}
          style={{ transformOrigin: `${zoomOrigin.x}% ${zoomOrigin.y}%` }}
        />

        {gallery.length > 1 && (
          <>
            <button
              aria-label="Ảnh trước"
              className="gallery-nav-btn is-prev"
              onClick={() => stepImage(-1)}
              type="button"
            >
              <ChevronLeft size={18} />
            </button>
            <button
              aria-label="Ảnh tiếp theo"
              className="gallery-nav-btn is-next"
              onClick={() => stepImage(1)}
              type="button"
            >
              <ChevronRight size={18} />
            </button>
          </>
        )}

        <div className="detail-gallery-bottom-bar">
          <span className="detail-gallery-caption">{current.caption}</span>
          <button
            className="detail-zoom-trigger"
            onClick={() => setLightboxOpen(true)}
            type="button"
          >
            <Expand size={13} />
            <span>
              Phóng to · {safeIndex + 1}/{gallery.length}
            </span>
          </button>
        </div>
      </div>

      {gallery.length > 1 && (
        <div aria-label="Ảnh thu nhỏ sản phẩm" className="detail-thumb-strip" role="list">
          {gallery.map((item, idx) => {
            const active = idx === safeIndex
            return (
              <button
                aria-current={active ? 'true' : undefined}
                aria-label={`Xem ${item.caption}`}
                className={`detail-thumb-btn ${active ? 'is-active' : ''}`}
                key={item.id}
                onClick={() => setActiveIndex(idx)}
                type="button"
              >
                <img
                  alt={item.caption}
                  loading="lazy"
                  onError={() => markFailed(item.id)}
                  src={resolveUrl(item)}
                />
              </button>
            )
          })}
        </div>
      )}

      {lightboxOpen && (
        <div
          aria-label={`Xem phóng to ảnh ${productName}`}
          aria-modal="true"
          className="detail-lightbox-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setLightboxOpen(false)
          }}
          role="dialog"
          ref={dialogRef}
          tabIndex={-1}
        >
          <div className="detail-lightbox-card">
            <button
              aria-label="Đóng xem ảnh"
              className="detail-lightbox-close"
              onClick={() => setLightboxOpen(false)}
              type="button"
            >
              <X size={20} />
            </button>

            <div className="detail-lightbox-stage">
              {gallery.length > 1 && (
                <button
                  aria-label="Ảnh trước"
                  className="gallery-nav-btn is-prev"
                  onClick={() => stepImage(-1)}
                  type="button"
                >
                  <ChevronLeft size={20} />
                </button>
              )}
              <img
                alt={current.caption || productName}
                onError={() => markFailed(current.id)}
                src={resolveUrl(current)}
              />
              {gallery.length > 1 && (
                <button
                  aria-label="Ảnh tiếp theo"
                  className="gallery-nav-btn is-next"
                  onClick={() => stepImage(1)}
                  type="button"
                >
                  <ChevronRight size={20} />
                </button>
              )}
            </div>

            <div className="detail-lightbox-footer">
              <span>{current.caption}</span>
              <span>
                {safeIndex + 1} / {gallery.length}
              </span>
            </div>
          </div>
        </div>
      )}
      </>
      )}
    </div>
  )
}

export default ProductGallery
