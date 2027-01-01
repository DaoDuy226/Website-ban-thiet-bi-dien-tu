import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { Link } from 'react-router-dom'
import { X } from 'lucide-react'
import { animate } from 'animejs'
import { useDialogFocus } from '../useDialogFocus'
import { fetchLoyaltyWheel, loyaltyError, refreshLoyalty, spinLoyaltyWheel } from '../../services/loyaltyService'
import './loyalty.css'

const radius = 136
const center = 140
function point(angle, distance = radius) {
  const rad = angle * Math.PI / 180
  return [center + distance * Math.sin(rad), center - distance * Math.cos(rad)]
}

function Wheel({ prizes, wheelRef }) {
  const slice = 360 / prizes.length
  return (
    <div className="loyalty-wheel">
      <div className="loyalty-pointer" aria-hidden="true" />
      <div className="loyalty-wheel-disc">
        <svg ref={wheelRef} viewBox="0 0 280 280" aria-hidden="true">
          {prizes.map((prize, index) => {
            const mid = index * slice
            const start = point(mid - slice / 2)
            const end = point(mid + slice / 2)
            const [x, y] = point(mid, 99)
            return (
              <g key={prize.id}>
                {prizes.length === 1
                  ? <circle cx={center} cy={center} r={radius} fill={prize.colorHex} />
                  : <path d={`M ${center} ${center} L ${start.join(' ')} A ${radius} ${radius} 0 ${slice > 180 ? 1 : 0} 1 ${end.join(' ')} Z`} fill={prize.colorHex} stroke="#fff" strokeWidth="1" />}
                <circle cx={x} cy={y} r="13" fill="#fff" />
                <text x={x} y={y} textAnchor="middle" dominantBaseline="central" fill="#132241" fontSize="13" fontWeight="700">{index + 1}</text>
              </g>
            )
          })}
          <circle cx={center} cy={center} r="19" fill="#fff" />
          <circle cx={center} cy={center} r="9" fill="#152b54" />
        </svg>
      </div>
    </div>
  )
}

function remainingTime(seconds) {
  return [Math.floor(seconds / 3600), Math.floor(seconds % 3600 / 60), seconds % 60]
    .map((value) => String(value).padStart(2, '0')).join(':')
}

export default function LuckyWheelModal({ onClose }) {
  const dialogRef = useRef(null)
  const wheelRef = useRef(null)
  const inFlight = useRef(false)
  const spinController = useRef(null)
  const [wheel, setWheel] = useState(null)
  const [attempt, setAttempt] = useState(0)
  const [busy, setBusy] = useState(false)
  const [drawing, setDrawing] = useState(null)
  const [result, setResult] = useState(null)
  const [error, setError] = useState('')
  const [copyStatus, setCopyStatus] = useState('')
  const [time, setTime] = useState(Date.now)
  useDialogFocus(dialogRef)

  useEffect(() => {
    const controller = new AbortController()
    fetchLoyaltyWheel(controller.signal).then((data) => {
      if (!controller.signal.aborted) setWheel(data)
    }).catch((failure) => {
      if (!controller.signal.aborted) setError(loyaltyError(failure, 'Không thể tải vòng quay.'))
    })
    return () => controller.abort()
  }, [attempt])

  useEffect(() => () => spinController.current?.abort(), [])
  useEffect(() => {
    if (!wheel?.nextSpinAtUtc || wheel.canSpinToday) return
    const timer = setInterval(() => setTime(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [wheel])

  useEffect(() => {
    if (!drawing || !wheelRef.current) return
    const target = 2160 - drawing.prizeIndex * (360 / drawing.prizes.length)
    function finish() {
      setResult(drawing)
      setDrawing(null)
      setBusy(false)
      inFlight.current = false
    }
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      wheelRef.current.style.transform = `rotate(${target}deg)`
      finish()
      return
    }
    const motion = animate(wheelRef.current, { rotate: [0, target], duration: 2900, ease: 'outQuart', onComplete: finish })
    return () => motion.cancel()
  }, [drawing])

  const seconds = Math.max(0, Math.ceil((Date.parse(wheel?.nextSpinAtUtc) - time) / 1000))
  const canSpin = wheel?.canSpinToday || seconds === 0

  async function spin() {
    if (inFlight.current || !canSpin || !wheel.prizes.length) return
    inFlight.current = true
    setBusy(true)
    setError('')
    setResult(null)
    setCopyStatus('')
    const controller = new AbortController()
    spinController.current = controller
    try {
      const data = await spinLoyaltyWheel(controller.signal)
      if (controller.signal.aborted) return
      setWheel({ prizes: data.prizes, nextSpinAtUtc: data.nextSpinAtUtc, canSpinToday: false })
      setDrawing(data)
      refreshLoyalty()
    } catch (failure) {
      if (controller.signal.aborted) return
      setError(loyaltyError(failure, 'Không thể xác nhận kết quả. Vui lòng kiểm tra ví voucher hoặc thử lại.'))
      setAttempt((value) => value + 1)
      setBusy(false)
      inFlight.current = false
    }
  }

  async function copyCode() {
    try {
      await navigator.clipboard.writeText(result.couponCode)
      setCopyStatus('Đã sao chép mã.')
    } catch {
      setCopyStatus('Không thể sao chép tự động. Bạn có thể chọn mã ở trên.')
    }
  }

  return createPortal(
    <div className="loyalty-backdrop">
      <section ref={dialogRef} tabIndex={-1} role="dialog" aria-modal="true" aria-labelledby="loyalty-wheel-title"
        className="loyalty-dialog" onKeyDown={(event) => {
          if (event.key === 'Escape' && !busy) {
            event.preventDefault()
            onClose()
          }
        }}>
        <div className="loyalty-dialog-heading">
          <div><h2 id="loyalty-wheel-title">Vòng quay voucher</h2><p>Mỗi tài khoản có một lượt mỗi ngày theo giờ Việt Nam.</p></div>
          <button type="button" className="order-secondary loyalty-close" aria-label="Đóng vòng quay" onClick={onClose} disabled={busy}><X size={19} /></button>
        </div>
        {!wheel && !error && <p role="status">Đang tải vòng quay…</p>}
        {error && <p role="alert" className="loyalty-error">{error}</p>}
        {!wheel && error && <button type="button" className="order-secondary" onClick={() => { setError(''); setAttempt((value) => value + 1) }}>Thử lại</button>}
        {wheel?.prizes.length > 0 && (
          <div className="loyalty-wheel-content">
            <Wheel prizes={wheel.prizes} wheelRef={wheelRef} />
            <div className="loyalty-wheel-actions">
              {result && (
                <div role="status" className="loyalty-wheel-result">
                  <strong>{result.prizeLabel}</strong>
                  {result.couponCode && (
                    <>
                      <p className="loyalty-code">{result.couponCode}</p>
                      <button type="button" className="order-secondary" onClick={copyCode}>Sao chép mã</button>
                      <Link className="order-secondary" to="/checkout" state={{ walletClaimId: result.walletClaimId }}>Dùng tại thanh toán</Link>
                      <small>{copyStatus}</small>
                    </>
                  )}
                </div>
              )}
              <button type="button" className="button-primary" onClick={spin} disabled={busy || !canSpin}>{busy ? 'Đang quay…' : 'Quay ngay'}</button>
              {!canSpin && !busy && <p>Lượt tiếp theo sau <span className="loyalty-code">{remainingTime(seconds)}</span></p>}
              <details><summary>Danh sách ô thưởng</summary><ol>{wheel.prizes.map((prize) => <li key={prize.id}>{prize.label}</li>)}</ol></details>
            </div>
          </div>
        )}
        {wheel?.prizes.length === 0 && <p>Vòng quay hiện chưa có ô thưởng đang bật.</p>}
      </section>
    </div>, document.body,
  )
}
