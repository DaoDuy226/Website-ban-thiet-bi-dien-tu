import { useRef, useState } from 'react'
import '../../styles/trueScale.css'

const storageKey = 'mach_px_per_mm'
const defaultScale = 96 / 25.4
const colors = ['#2563eb', '#db2777', '#059669', '#c2410c']
const references = {
  card: { width: 85.6, height: 53.98, label: 'Thẻ ATM / thẻ sinh viên' },
  a4: { width: 210, height: 297, label: 'Giấy A4' },
}

function readScale() {
  try {
    const value = Number(localStorage.getItem(storageKey))
    if (value >= 1 && value <= 12) return value
  } catch {
    // The chart also works without persistent storage.
  }
  return defaultScale
}

export default function TrueScaleComparator({ devices }) {
  const [scale, setScale] = useState(readScale)
  const [draft, setDraft] = useState(scale)
  const [mode, setMode] = useState('side')
  const [reference, setReference] = useState('')
  const calibration = useRef(null)
  const chosen = devices.slice(0, 4)
  const measured = chosen.flatMap(({ id, name, dimensions }, index) => {
    const { widthMm, heightMm, thicknessMm } = dimensions ?? {}
    if (![widthMm, heightMm].every(value => Number.isFinite(value) && value > 0)) return []
    const depth = Number.isFinite(thicknessMm) && thicknessMm > 0 ? thicknessMm : 0
    return [{ id, name, width: widthMm, height: heightMm, depth, color: colors[index] }]
  })
  const ref = references[reference]
  const height = Math.max(0, ...measured.map(item => item.height), ref?.height ?? 0)
  const itemWidths = measured.map(item => item.width + (mode === 'side' && item.depth ? item.depth + 3 : 0))
  const groupWidth = mode === 'side' ? itemWidths.reduce((sum, width) => sum + width + 8, 0) : Math.max(0, ...itemWidths) + 8
  const width = Math.ceil(groupWidth + (ref?.width ?? 0) + 24)
  const chartHeight = Math.ceil(height + 18)
  const bottom = chartHeight - 8

  function save(value) {
    setScale(value)
    setDraft(value)
    try {
      if (value === defaultScale) localStorage.removeItem(storageKey)
      else localStorage.setItem(storageKey, String(value))
    } catch {
      // Keep the calibration for this visit.
    }
    calibration.current?.close()
  }

  return (
    <section aria-label="So sánh kích thước thực" className="true-scale">
      <h2>So sánh kích thước 1:1</h2>
      <p>Hiệu chuẩn bằng thẻ thật trên màn hình đang dùng. Cuộn trong khung để xem bản vẽ lớn.</p>
      <div className="true-scale-controls">
        <button type="button" aria-pressed={mode === 'side'} onClick={() => setMode('side')}>Đặt cạnh nhau</button>
        <button type="button" aria-pressed={mode === 'overlay'} onClick={() => setMode('overlay')}>Xếp chồng</button>
        <label>Vật tham chiếu <select value={reference} onChange={event => setReference(event.target.value)}>
          <option value="">Ẩn</option>
          <option value="card">{references.card.label}</option>
          <option value="a4">{references.a4.label}</option>
        </select></label>
        <button type="button" onClick={() => { setDraft(scale); calibration.current.showModal() }}>Hiệu chuẩn</button>
      </div>
      {measured.length !== chosen.length && <p>Chưa có số đo cho {chosen.filter(item => !measured.some(entry => entry.id === item.id)).map(item => item.name).join(', ')}.</p>}
      {(measured.length > 0 || ref) && (
        <div className="true-scale-scroll" tabIndex={0} role="region" aria-label="Bản vẽ tỷ lệ có thể cuộn">
          <svg role="img" aria-label="Kích thước thiết bị theo milimét" viewBox={`0 0 ${width} ${chartHeight}`} width={width * scale} height={chartHeight * scale}>
            <path d={`M10 8V${bottom}H${width - 4}`} stroke="currentColor" fill="none" strokeWidth=".35" />
            {Array.from({ length: Math.floor((width - 14) / 10) + 1 }, (_, i) => (
              <text key={i} x={10 + i * 10} y={bottom + 5} fontSize="2.5" fill="currentColor" textAnchor="middle">{i * 10}</text>
            ))}
            {Array.from({ length: Math.floor(height / 10) + 1 }, (_, i) => (
              <text key={i} x="8" y={bottom - i * 10} fontSize="2.5" fill="currentColor" textAnchor="end">{i * 10}</text>
            ))}
            {measured.map((item, index) => {
              const x = mode === 'side'
                ? 14 + itemWidths.slice(0, index).reduce((sum, value) => sum + value + 8, 0)
                : 14 + (groupWidth - 8 - item.width) / 2
              return <g key={item.id}>
                <title>{item.name} · {item.width} × {item.height} mm</title>
                <rect x={x} y={bottom - item.height} width={item.width} height={item.height} fill={item.color} fillOpacity=".18" stroke={item.color} strokeWidth=".55" />
                {mode === 'side' && item.depth > 0 && <rect x={x + item.width + 3} y={bottom - item.height} width={item.depth} height={item.height} fill={item.color} fillOpacity=".36" stroke={item.color} strokeWidth=".45" />}
              </g>
            })}
            {ref && <rect x={14 + groupWidth} y={bottom - ref.height} width={ref.width} height={ref.height} fill="none" stroke="currentColor" strokeWidth=".45" strokeDasharray="2 1"><title>{ref.label}</title></rect>}
          </svg>
        </div>
      )}
      {measured.length > 0 && <ul className="true-scale-legend">{measured.map(item => (
        <li key={item.id}><span style={{ backgroundColor: item.color }} /> {item.name} · {item.width} × {item.height}{item.depth > 0 ? ` × ${item.depth}` : ''} mm</li>
      ))}</ul>}
      <dialog ref={calibration} className="true-scale-dialog" aria-label="Hiệu chuẩn bằng thẻ">
        <h3>Hiệu chuẩn tỷ lệ</h3>
        <p>Đặt thẻ thật lên khung rồi chỉnh đến khi chiều rộng khớp.</p>
        <div className="true-scale-scroll"><div className="true-scale-card" style={{ width: 85.6 * draft, height: 53.98 * draft }}>85,6 × 53,98 mm</div></div>
        <label>Tỷ lệ (px/mm) <input type="range" min="1" max="12" step="0.01" value={draft} onChange={event => setDraft(Number(event.target.value))} /> <output>{draft.toFixed(2)}</output></label>
        <div className="true-scale-controls">
          <button type="button" onClick={() => save(draft)}>Lưu hiệu chuẩn</button>
          <button type="button" onClick={() => save(defaultScale)}>Đặt lại mặc định</button>
          <button type="button" onClick={() => calibration.current.close()}>Đóng</button>
        </div>
      </dialog>
    </section>
  )
}
