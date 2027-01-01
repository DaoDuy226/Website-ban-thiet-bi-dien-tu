import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { Link } from 'react-router-dom'
import { X } from 'lucide-react'
import { animate } from 'animejs'
import { useDialogFocus } from '../useDialogFocus'
import { fetchLoyaltyWheel, loyaltyError, refreshLoyalty, spinLoyaltyWheel } from '../../services/loyaltyService'
import { layoutWheelLabel, wheelInk } from '../../utils/wheelLabel'
import './loyalty.css'

const radius = 116
const center = 140
const bulbs = Array.from({ length: 24 }, (_, index) => index * 15)

function point(angle, distance = radius) {
  const rad = angle * Math.PI / 180
  return [center + distance * Math.sin(rad), center - distance * Math.cos(rad)]
}

function Wheel({ prizes, wheelRef, spinning, winner }) {
  const slice = 360 / prizes.length
  return (
    <div className={`loyalty-wheel${spinning ? ' is-spinning' : ''}${winner != null ? ' has-winner' : ''}`} aria-hidden="true">
      <svg className="loyalty-wheel-rim" viewBox="0 0 280 280">
        <defs>
          <linearGradient id="loyalty-gold" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stopColor="#ffe08a" /><stop offset=".45" stopColor="#f5ac2e" /><stop offset="1" stopColor="#c87a0c" />
          </linearGradient>
        </defs>
        <circle cx={center} cy={center} r="138" fill="url(#loyalty-gold)" />
        <circle cx={center} cy={center} r="119" fill="#a9630a" />
        {bulbs.map((angle) => {
          const [cx, cy] = point(angle, 128)
          return <circle key={angle} className="loyalty-bulb" cx={cx} cy={cy} r="3.6" />
        })}
      </svg>
      <svg ref={wheelRef} className="loyalty-wheel-disc" viewBox="0 0 280 280">
        <defs>
          <radialGradient id="loyalty-shade" gradientUnits="userSpaceOnUse" cx={center} cy={center} r={radius}>
            <stop offset="0" stopColor="#fff" stopOpacity=".2" /><stop offset=".7" stopColor="#fff" stopOpacity="0" /><stop offset="1" stopColor="#000" stopOpacity=".22" />
          </radialGradient>
        </defs>
        <circle cx={center} cy={center} r={radius} fill="#150f45" />
        {prizes.map((prize, index) => {
          const mid = index * slice
          const start = point(mid - slice / 2)
          const end = point(mid + slice / 2)
          const ink = wheelInk(prize.colorHex)
          return (
            <g key={prize.id} className={`loyalty-slice${index === winner ? ' is-winner' : ''}`}>
              {prizes.length === 1
                ? <circle cx={center} cy={center} r={radius} fill={prize.colorHex} />
                : <path d={`M ${center} ${center} L ${start.join(' ')} A ${radius} ${radius} 0 ${slice > 180 ? 1 : 0} 1 ${end.join(' ')} Z`} fill={prize.colorHex} stroke="#fff" strokeWidth="1.5" />}
              <g transform={`rotate(${mid} ${center} ${center})`} fill={ink} textAnchor="middle">
                {layoutWheelLabel(prize.label, slice).map((line, row) => (
                  <text key={row} x={center} y={center - line.distance} dominantBaseline="central" fontSize={line.size} fontWeight={line.big ? 800 : 600}>{line.text}</text>
                ))}
              </g>
            </g>
          )
        })}
        <circle cx={center} cy={center} r={radius} fill="url(#loyalty-shade)" />
      </svg>
      <svg className="loyalty-wheel-top" viewBox="0 0 280 280">
        <defs>
          <radialGradient id="loyalty-pearl" cx=".38" cy=".32" r=".75">
            <stop offset="0" stopColor="#fff" /><stop offset=".6" stopColor="#eef1f8" /><stop offset="1" stopColor="#b9c2d6" />
          </radialGradient>
          <linearGradient id="loyalty-pin" x1="0" y1="0" x2="1" y2="0">
            <stop offset="0" stopColor="#ff5c7f" /><stop offset=".55" stopColor="#f02d57" /><stop offset="1" stopColor="#b80f3a" />
          </linearGradient>
        </defs>
        <circle cx={center} cy={center} r="25" fill="url(#loyalty-gold)" />
        <circle cx={center} cy={center} r="17" fill="url(#loyalty-pearl)" />
        <path className="loyalty-pin" d="M140 35 C134 23 125 17 125 6 A15 15 0 0 1 155 6 C155 17 146 23 140 35 Z" fill="url(#loyalty-pin)" />
        <circle cx={center} cy="5" r="5" fill="#fff" fillOpacity=".9" />
      </svg>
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
    const motion = animate(wheelRef.current, { rotate: [0, target], duration: 4200, ease: 'outQuart', onComplete: finish })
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
            <div className="loyalty-wheel-stage">
              <Wheel prizes={wheel.prizes} wheelRef={wheelRef} spinning={busy} winner={result?.prizeIndex} />
            </div>
            <div className="loyalty-wheel-actions">
              {result && (
                <div role="status" className={`loyalty-wheel-result${result.couponCode ? ' is-win' : ''}`}>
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
              <button type="button" className="button-primary loyalty-spin" onClick={spin} disabled={busy || !canSpin}>{busy ? 'Đang quay…' : 'Quay ngay'}</button>
              {!canSpin && !busy && <p>Lượt tiếp theo sau <span className="loyalty-code">{remainingTime(seconds)}</span></p>}
              <h3 className="loyalty-prize-title">Giải thưởng trên vòng quay</h3>
              <ul className="loyalty-prize-list">
                {wheel.prizes.map((prize) => <li key={prize.id}><span style={{ background: prize.colorHex }} aria-hidden="true" />{prize.label}</li>)}
              </ul>
            </div>
          </div>
        )}
        {wheel?.prizes.length === 0 && <p>Vòng quay hiện chưa có ô thưởng đang bật.</p>}
      </section>
    </div>, document.body,
  )
}
