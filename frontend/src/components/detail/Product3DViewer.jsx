import { useRef, useState } from 'react'
import { PRODUCT_FALLBACK_SVG } from '../../utils/productFallback'
import '../../styles/trueScale.css'

export default function Product3DViewer({ images, productName, colorHex, imageRef }) {
  const frames = [...images].sort((first, second) => (first.sortOrder ?? 0) - (second.sortOrder ?? 0))
  const [index, setIndex] = useState(0)
  const [tilt, setTilt] = useState({ x: 0, y: 0 })
  const pointer = useRef(null)
  const frameIndex = frames.length ? index % frames.length : 0
  const frame = frames[frameIndex]
  const color = /^#[\da-f]{6}$/i.test(colorHex ?? '') ? colorHex : undefined

  function step(delta) {
    if (frames.length > 1) setIndex(previous => (previous + delta + frames.length) % frames.length)
  }

  function move(event) {
    const drag = pointer.current
    if (drag?.id === event.pointerId && Math.abs(event.clientX - drag.x) >= 32) {
      step(event.clientX < drag.x ? 1 : -1)
      drag.x = event.clientX
    }
    const bounds = event.currentTarget.getBoundingClientRect()
    setTilt({
      x: ((event.clientX - bounds.left) / bounds.width - 0.5) * 2,
      y: ((event.clientY - bounds.top) / bounds.height - 0.5) * 2,
    })
  }

  function reset() {
    pointer.current = null
    setTilt({ x: 0, y: 0 })
  }

  return (
    <div className="product-turntable" style={{ '--viewer-accent': color }}>
      <div className="product-turntable-stage"
        onPointerDown={event => {
          if (!event.isPrimary || event.button !== 0) return
          pointer.current = { id: event.pointerId, x: event.clientX }
          event.currentTarget.setPointerCapture(event.pointerId)
        }}
        onPointerMove={move} onPointerUp={reset} onPointerCancel={reset} onLostPointerCapture={reset}
        onPointerLeave={() => { if (!pointer.current) reset() }}
        style={{ '--viewer-rx': `${-tilt.y * 10}deg`, '--viewer-ry': `${tilt.x * 10}deg`, '--viewer-glare-x': `${(tilt.x + 1) * 50}%`, '--viewer-glare-y': `${(tilt.y + 1) * 50}%` }}>
        <div className="product-turntable-card">
          <img ref={imageRef} src={frame?.url || PRODUCT_FALLBACK_SVG} alt={frame?.caption || productName} draggable={false}
            onError={event => { if (event.currentTarget.getAttribute('src') !== PRODUCT_FALLBACK_SVG) event.currentTarget.src = PRODUCT_FALLBACK_SVG }} />
        </div>
      </div>
      <div className="true-scale-controls">
        <button type="button" disabled={frames.length < 2} onClick={() => step(-1)}>Góc trước</button>
        <span aria-live="polite">{frames.length ? `${frameIndex + 1} / ${frames.length}` : 'Chưa có ảnh'}</span>
        <button type="button" disabled={frames.length < 2} onClick={() => step(1)}>Góc tiếp theo</button>
      </div>
    </div>
  )
}
