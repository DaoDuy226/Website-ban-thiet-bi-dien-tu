import { useEffect, useMemo, useRef, useState } from 'react'
import { ChevronLeft, ChevronRight, MoveHorizontal } from 'lucide-react'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import { computeTilt, sanitizeColorHex, sortViewerImages } from '../../utils/trueScale'
import '../../styles/trueScale.css'

const DRAG_STEP_PX = 32

function readReducedMotionPreference() {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return false
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches
}

export default function Product3DViewer({ images = [], productName = '', colorHex, imageRef }) {
  const frames = useMemo(() => sortViewerImages(images), [images])
  const [index, setIndex] = useState(0)
  const [tilt, setTilt] = useState({ rotateX: 0, rotateY: 0, glareX: 50, glareY: 50 })
  const [dragging, setDragging] = useState(false)
  const [reducedMotion, setReducedMotion] = useState(readReducedMotionPreference)
  const [failedUrls, setFailedUrls] = useState(() => new Set())
  const pointer = useRef(null)

  useEffect(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return undefined
    const media = window.matchMedia('(prefers-reduced-motion: reduce)')
    const onChange = (event) => {
      setReducedMotion(event.matches)
      if (event.matches) {
        setTilt({ rotateX: 0, rotateY: 0, glareX: 50, glareY: 50 })
      }
    }
    media.addEventListener('change', onChange)
    return () => media.removeEventListener('change', onChange)
  }, [])

  const frameIndex = frames.length ? ((index % frames.length) + frames.length) % frames.length : 0
  const frame = frames[frameIndex]
  const accentColor = sanitizeColorHex(colorHex)
  const activeSrc = frame?.url && !failedUrls.has(frame.url) ? frame.url : PRODUCT_FALLBACK_SVG

  function step(delta) {
    if (frames.length > 1) {
      setIndex((previous) => (previous + delta + frames.length) % frames.length)
    }
  }

  function handleDotKeyDown(event) {
    const tabs = [...event.currentTarget.querySelectorAll('[role="tab"]')]
    const focused = tabs.indexOf(event.target)
    if (focused < 0) return
    let next
    switch (event.key) {
      case 'ArrowLeft': next = (focused - 1 + tabs.length) % tabs.length; break
      case 'ArrowRight': next = (focused + 1) % tabs.length; break
      case 'Home': next = 0; break
      case 'End': next = tabs.length - 1; break
      default: return
    }
    event.preventDefault()
    setIndex(next)
    tabs[next].focus()
  }

  function handlePointerDown(event) {
    if (!event.isPrimary) return
    if (event.pointerType === 'mouse' && event.button !== 0) return
    pointer.current = { id: event.pointerId, x: event.clientX }
    setDragging(true)
    try {
      event.currentTarget.setPointerCapture(event.pointerId)
    } catch {
      // Một số môi trường giả lập không hỗ trợ setPointerCapture
    }
  }

  function handlePointerMove(event) {
    const drag = pointer.current
    if (drag?.id === event.pointerId && Math.abs(event.clientX - drag.x) >= DRAG_STEP_PX) {
      step(event.clientX < drag.x ? 1 : -1)
      drag.x = event.clientX
    }

    if (reducedMotion) return
    const rect = event.currentTarget.getBoundingClientRect()
    setTilt(
      computeTilt({
        clientX: event.clientX,
        clientY: event.clientY,
        rect,
        maxDeg: 10,
        reducedMotion,
      }),
    )
  }

  function resetInteraction() {
    pointer.current = null
    setDragging(false)
    setTilt({ rotateX: 0, rotateY: 0, glareX: 50, glareY: 50 })
  }

  function handleKeyDown(event) {
    if (event.key === 'ArrowLeft') {
      event.preventDefault()
      step(-1)
    } else if (event.key === 'ArrowRight') {
      event.preventDefault()
      step(1)
    }
  }

  function markImageFailed(url) {
    if (!url) return
    setFailedUrls((prev) => {
      if (prev.has(url)) return prev
      const next = new Set(prev)
      next.add(url)
      return next
    })
  }

  return (
    <div
      className="product-turntable"
      style={accentColor ? { '--viewer-accent': accentColor } : undefined}
    >
      <div
        aria-label={`Trình xem 3D và 360 độ của ${productName}`}
        className={`product-turntable-stage ${dragging ? 'is-dragging' : ''} ${reducedMotion ? 'is-reduced-motion' : ''}`}
        onKeyDown={handleKeyDown}
        onLostPointerCapture={resetInteraction}
        onPointerCancel={resetInteraction}
        onPointerDown={handlePointerDown}
        onPointerLeave={() => {
          if (!pointer.current) resetInteraction()
        }}
        onPointerMove={handlePointerMove}
        onPointerUp={resetInteraction}
        role="region"
        style={{
          '--viewer-rx': `${tilt.rotateX}deg`,
          '--viewer-ry': `${tilt.rotateY}deg`,
          '--viewer-glare-x': `${tilt.glareX}%`,
          '--viewer-glare-y': `${tilt.glareY}%`,
        }}
        tabIndex={0}
      >
        <div className="product-turntable-card">
          <img
            alt={frame?.caption || productName}
            draggable={false}
            onError={() => markImageFailed(frame?.url)}
            ref={imageRef}
            src={activeSrc}
          />
        </div>

        <div className="product-turntable-hint">
          <MoveHorizontal size={14} aria-hidden="true" />
          <span>
            {frames.length > 1
              ? reducedMotion
                ? 'Kéo ngang hoặc dùng phím mũi tên để đổi góc nhìn'
                : 'Kéo ngang để xoay góc · Rê chuột để nghiêng 3D'
              : reducedMotion
                ? 'Chế độ giảm chuyển động đang bật'
                : 'Rê chuột hoặc chạm để xem hiệu ứng nghiêng 3D'}
          </span>
        </div>
      </div>

      <div className="product-turntable-bar">
        <button
          aria-label="Góc nhìn trước"
          className="true-scale-btn-secondary"
          disabled={frames.length < 2}
          onClick={() => step(-1)}
          type="button"
        >
          <ChevronLeft size={15} aria-hidden="true" />
          <span>Góc trước</span>
        </button>

        <div className="product-turntable-meta">
          <span aria-live="polite" className="product-turntable-counter">
            {frames.length ? `${frameIndex + 1} / ${frames.length}` : 'Chưa có ảnh'}
          </span>
          {accentColor && (
            <span className="product-turntable-color-badge" title={`Màu biến thể ${accentColor}`}>
              <span className="product-turntable-color-dot" style={{ backgroundColor: accentColor }} aria-hidden="true" />
              <span>Viền theo màu máy</span>
            </span>
          )}
        </div>

        <button
          aria-label="Góc nhìn tiếp theo"
          className="true-scale-btn-secondary"
          disabled={frames.length < 2}
          onClick={() => step(1)}
          type="button"
        >
          <span>Góc tiếp theo</span>
          <ChevronRight size={15} aria-hidden="true" />
        </button>
      </div>

      {frames.length > 1 && (
        <div aria-label="Chọn nhanh góc nhìn" className="product-turntable-dots" onKeyDown={handleDotKeyDown} role="tablist">
          {frames.map((item, idx) => (
            <button
              aria-label={`Xem góc ${idx + 1}: ${item.caption || productName}`}
              aria-selected={idx === frameIndex}
              className={`product-turntable-dot ${idx === frameIndex ? 'is-active' : ''}`}
              key={item.id ?? `${item.url}-${idx}`}
              onClick={() => setIndex(idx)}
              role="tab"
              tabIndex={idx === frameIndex ? 0 : -1}
              type="button"
            />
          ))}
        </div>
      )}
    </div>
  )
}
