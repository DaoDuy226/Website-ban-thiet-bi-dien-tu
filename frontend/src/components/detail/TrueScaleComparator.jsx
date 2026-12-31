import { useEffect, useMemo, useRef, useState } from 'react'
import { Layers, Maximize2, Minus, Plus, RotateCcw, Ruler, SlidersHorizontal, X } from 'lucide-react'
import {
  clampPxPerMm,
  computeTrueScaleLayout,
  DEFAULT_PX_PER_MM,
  FORM_FACTOR_LABELS,
  formatDimensionsSummary,
  formatMmValue,
  formatWeightSummary,
  MAX_PX_PER_MM,
  MIN_PX_PER_MM,
  readStoredPxPerMm,
  REFERENCE_OBJECTS,
  writeStoredPxPerMm,
} from '../../utils/trueScale'
import '../../styles/trueScale.css'

function DeviceSilhouette({ item, isOverlay }) {
  const { frontX: x, frontY: y, widthMm: w, heightMm: h, color, formFactor } = item
  const fillOpacity = isOverlay ? 0.14 : 0.18
  const strokeWidth = isOverlay ? 0.7 : 0.6
  const strapHeight = formFactor === 'watch' ? Math.min(6, h * 0.14) : 0
  const rx =
    formFactor === 'phone'
      ? Math.min(8, w * 0.12)
      : formFactor === 'watch'
        ? Math.min(10, w * 0.24)
        : formFactor === 'tablet'
          ? Math.min(8, w * 0.05)
          : formFactor === 'laptop'
            ? 3
            : Math.min(6, Math.min(w, h) * 0.14)

  return (
    <g className="true-scale-device-shape">
      <title>
        {item.name} · {formatDimensionsSummary(item)}
        {item.weightG ? ` · ${formatWeightSummary(item.weightG)}` : ''}
      </title>

      {formFactor === 'watch' && (
        <>
          <rect
            x={x + w * 0.22}
            y={y}
            width={w * 0.56}
            height={strapHeight}
            rx={1.5}
            fill={color}
            fillOpacity={fillOpacity * 0.8}
            stroke={color}
            strokeWidth={0.4}
          />
          <rect
            x={x + w * 0.22}
            y={y + h - strapHeight}
            width={w * 0.56}
            height={strapHeight}
            rx={1.5}
            fill={color}
            fillOpacity={fillOpacity * 0.8}
            stroke={color}
            strokeWidth={0.4}
          />
        </>
      )}

      <rect
        x={x}
        y={y + strapHeight}
        width={w}
        height={h - 2 * strapHeight}
        rx={rx}
        fill={color}
        fillOpacity={fillOpacity}
        stroke={color}
        strokeWidth={strokeWidth}
      />

      {formFactor === 'phone' && w >= 40 && h >= 80 && (
        <rect
          x={x + w / 2 - Math.min(11, w * 0.16)}
          y={y + 3.2}
          width={Math.min(22, w * 0.32)}
          height={2.8}
          rx={1.4}
          fill={color}
          fillOpacity={0.55}
        />
      )}

      {formFactor === 'laptop' && w >= 120 && h >= 80 && (
        <line
          x1={x + 4}
          y1={y + h - 4.5}
          x2={x + w - 4}
          y2={y + h - 4.5}
          stroke={color}
          strokeWidth={0.5}
          strokeOpacity={0.65}
        />
      )}

      {!isOverlay && item.sideX !== null && item.thicknessMm && (
        <g className="true-scale-thickness">
          <title>
            Độ dày {item.name}: {formatMmValue(item.thicknessMm)} mm
          </title>
          <rect
            x={item.sideX}
            y={item.sideY}
            width={item.thicknessMm}
            height={h}
            rx={Math.min(2, item.thicknessMm * 0.4)}
            fill={color}
            fillOpacity={0.34}
            stroke={color}
            strokeWidth={0.45}
          />
        </g>
      )}
    </g>
  )
}

export default function TrueScaleComparator({ devices = [] }) {
  const [calibrationState, setCalibrationState] = useState(() => readStoredPxPerMm())
  const [draftScale, setDraftScale] = useState(calibrationState.scale)
  const [mode, setMode] = useState('side')
  const [referenceId, setReferenceId] = useState('')
  const dialogRef = useRef(null)

  const layout = useMemo(
    () => computeTrueScaleLayout({ devices, mode, referenceId }),
    [devices, mode, referenceId],
  )

  const scale = calibrationState.scale
  const isOverlay = layout.mode === 'overlay'
  const svgWidthPx = Math.round(layout.viewWidthMm * scale)
  const svgHeightPx = Math.round(layout.viewHeightMm * scale)
  const hasDrawing = layout.measured.length > 0 || Boolean(layout.reference)
  const ppi = Math.round(draftScale * 25.4)

  function openCalibration() {
    setDraftScale(scale)
    if (dialogRef.current && !dialogRef.current.open) {
      dialogRef.current.showModal()
    }
  }

  function closeCalibration() {
    dialogRef.current?.close()
  }

  function applyScale(nextValue) {
    const saved = writeStoredPxPerMm(nextValue)
    setCalibrationState(saved)
    setDraftScale(saved.scale)
    closeCalibration()
  }

  function stepDraft(delta) {
    setDraftScale((prev) => Number(clampPxPerMm(prev + delta).toFixed(2)))
  }

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return undefined
    function handleCancel(event) {
      event.preventDefault()
      dialog.close()
    }
    dialog.addEventListener('cancel', handleCancel)
    return () => dialog.removeEventListener('cancel', handleCancel)
  }, [])

  return (
    <section aria-label="So sánh kích thước thực 1:1" className="true-scale">
      <div className="true-scale-header">
        <div className="true-scale-heading">
          <div className="true-scale-title-row">
            <Ruler size={18} aria-hidden="true" />
            <h2>So sánh kích thước thực 1:1</h2>
            <span className={`true-scale-status-pill ${calibrationState.calibrated ? 'is-calibrated' : ''}`}>
              {calibrationState.calibrated
                ? `Đã hiệu chuẩn · ${scale.toFixed(2)} px/mm`
                : `Mặc định 96 DPI · ${scale.toFixed(2)} px/mm`}
            </span>
          </div>
          <p className="true-scale-subtitle">
            Đối chiếu tỷ lệ vật lý (mm) giữa 1–4 thiết bị. Dùng thẻ ATM hoặc thẻ sinh viên để hiệu chuẩn đúng kích thước thật trên màn hình của bạn.
          </p>
        </div>

        <div className="true-scale-controls" role="toolbar" aria-label="Điều khiển so sánh kích thước">
          <div className="true-scale-segmented" role="group" aria-label="Chế độ hiển thị">
            <button
              aria-pressed={!isOverlay}
              onClick={() => setMode('side')}
              type="button"
            >
              <Maximize2 size={14} aria-hidden="true" />
              <span>Đặt cạnh nhau</span>
            </button>
            <button
              aria-pressed={isOverlay}
              onClick={() => setMode('overlay')}
              type="button"
            >
              <Layers size={14} aria-hidden="true" />
              <span>Xếp chồng</span>
            </button>
          </div>

          <label className="true-scale-ref-picker">
            <span>Vật tham chiếu</span>
            <select
              aria-label="Chọn vật tham chiếu"
              onChange={(event) => setReferenceId(event.target.value)}
              value={referenceId}
            >
              <option value="">Ẩn vật tham chiếu</option>
              <option value="card">
                {REFERENCE_OBJECTS.card.label} ({REFERENCE_OBJECTS.card.shortLabel})
              </option>
              <option value="a4">
                {REFERENCE_OBJECTS.a4.label} ({REFERENCE_OBJECTS.a4.shortLabel})
              </option>
            </select>
          </label>

          <button className="true-scale-calibrate-btn" onClick={openCalibration} type="button">
            <SlidersHorizontal size={14} aria-hidden="true" />
            <span>Hiệu chuẩn màn hình</span>
          </button>
        </div>
      </div>

      {layout.unmeasured.length > 0 && (
        <div className="true-scale-notice" role="status">
          Chưa có số đo kích thước cho:{' '}
          <strong>{layout.unmeasured.map((item) => item.name).join(', ')}</strong>.
        </div>
      )}

      {hasDrawing ? (
        <div
          aria-label="Bản vẽ kích thước theo tỷ lệ milimét (có thể cuộn)"
          className="true-scale-scroll"
          role="region"
          tabIndex={0}
        >
          <svg
            aria-label="Biểu đồ so sánh kích thước thực theo milimét"
            height={svgHeightPx}
            role="img"
            viewBox={`0 0 ${layout.viewWidthMm} ${layout.viewHeightMm}`}
            width={svgWidthPx}
          >
            {/* Lưới nền nhẹ theo trục mm */}
            <g className="true-scale-grid" aria-hidden="true">
              {layout.xTicks.map((tick) => (
                <line
                  key={`gx-${tick.mm}`}
                  x1={tick.x}
                  x2={tick.x}
                  y1={layout.marginTop}
                  y2={layout.baselineY}
                />
              ))}
              {layout.yTicks.map((tick) => (
                <line
                  key={`gy-${tick.mm}`}
                  x1={layout.marginLeft}
                  x2={layout.viewWidthMm - layout.marginRight}
                  y1={tick.y}
                  y2={tick.y}
                />
              ))}
            </g>

            {/* Trục thước mm X & Y */}
            <path
              className="true-scale-axis"
              d={`M${layout.marginLeft} ${layout.marginTop}V${layout.baselineY}H${layout.viewWidthMm - layout.marginRight}`}
            />

            {layout.xTicks.map((tick) => (
              <g key={`tx-${tick.mm}`}>
                <line
                  className="true-scale-tick"
                  x1={tick.x}
                  x2={tick.x}
                  y1={layout.baselineY}
                  y2={layout.baselineY + 2}
                />
                <text
                  className="true-scale-tick-label"
                  textAnchor="middle"
                  x={tick.x}
                  y={layout.baselineY + 6.5}
                >
                  {tick.mm}
                </text>
              </g>
            ))}

            {layout.yTicks.map((tick) => (
              <g key={`ty-${tick.mm}`}>
                <line
                  className="true-scale-tick"
                  x1={layout.marginLeft - 2}
                  x2={layout.marginLeft}
                  y1={tick.y}
                  y2={tick.y}
                />
                <text
                  className="true-scale-tick-label"
                  dominantBaseline="middle"
                  textAnchor="end"
                  x={layout.marginLeft - 3.2}
                  y={tick.y}
                >
                  {tick.mm}
                </text>
              </g>
            ))}

            <text
              className="true-scale-unit-label"
              textAnchor="end"
              x={layout.marginLeft - 3}
              y={layout.marginTop - 3}
            >
              mm
            </text>

            {/* Hình dạng thiết bị theo tỷ lệ thật */}
            {layout.measured.map((item) => (
              <DeviceSilhouette isOverlay={isOverlay} item={item} key={item.id} />
            ))}

            {/* Vật tham chiếu (ATM / A4) */}
            {layout.reference && (
              <g className="true-scale-reference">
                <title>
                  {layout.reference.label} ({layout.reference.shortLabel})
                </title>
                <rect
                  className="true-scale-reference-rect"
                  height={layout.reference.heightMm}
                  rx={layout.reference.id === 'card' ? 3.2 : 0.8}
                  width={layout.reference.widthMm}
                  x={layout.reference.x}
                  y={layout.reference.y}
                />
                {layout.reference.id === 'card' && (
                  <rect
                    className="true-scale-reference-chip"
                    height={9}
                    rx={1.5}
                    width={12}
                    x={layout.reference.x + 10}
                    y={layout.reference.y + 18}
                  />
                )}
                <text
                  className="true-scale-reference-label"
                  textAnchor="middle"
                  x={layout.reference.x + layout.reference.widthMm / 2}
                  y={layout.reference.y + layout.reference.heightMm / 2 - 1}
                >
                  {layout.reference.id === 'card' ? 'Thẻ ATM' : 'Giấy A4'}
                </text>
                <text
                  className="true-scale-reference-sub"
                  textAnchor="middle"
                  x={layout.reference.x + layout.reference.widthMm / 2}
                  y={layout.reference.y + layout.reference.heightMm / 2 + 5}
                >
                  {layout.reference.shortLabel}
                </text>
              </g>
            )}
          </svg>
        </div>
      ) : (
        <div className="true-scale-empty">
          <p>
            Các sản phẩm đang chọn chưa có dữ liệu kích thước vật lý. Bạn vẫn có thể chọn vật tham chiếu hoặc hiệu chuẩn màn hình trước.
          </p>
        </div>
      )}

      {layout.measured.length > 0 && (
        <ul className="true-scale-legend">
          {layout.measured.map((item) => (
            <li className="true-scale-legend-item" key={item.id}>
              <span className="true-scale-swatch" style={{ backgroundColor: item.color }} aria-hidden="true" />
              <div className="true-scale-legend-copy">
                <strong>{item.name}</strong>
                <span>
                  {FORM_FACTOR_LABELS[item.formFactor]} · {formatDimensionsSummary(item)}
                  {item.weightG ? ` · ${formatWeightSummary(item.weightG)}` : ''}
                  {item.screenInch ? ` · ${formatMmValue(item.screenInch)}"` : ''}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}

      <dialog
        aria-label="Hiệu chuẩn tỷ lệ màn hình bằng thẻ ATM"
        className="true-scale-dialog"
        onClick={(event) => {
          if (event.target === dialogRef.current) closeCalibration()
        }}
        ref={dialogRef}
      >
        <div className="true-scale-dialog-head">
          <div>
            <h3>Hiệu chuẩn kích thước thực 1:1</h3>
            <p>Đặt thẻ ATM hoặc thẻ sinh viên chuẩn ISO (85.6 × 53.98 mm) lên màn hình và kéo thanh trượt cho vừa khít khung.</p>
          </div>
          <button aria-label="Đóng hộp thoại hiệu chuẩn" className="true-scale-close-btn" onClick={closeCalibration} type="button">
            <X size={18} />
          </button>
        </div>

        <div className="true-scale-dialog-stage">
          <div
            className="true-scale-card"
            style={{
              width: `${85.6 * draftScale}px`,
              height: `${53.98 * draftScale}px`,
            }}
          >
            <span className="true-scale-card-chip" aria-hidden="true" />
            <strong>Thẻ ATM / Thẻ sinh viên</strong>
            <span>85.6 × 53.98 mm</span>
          </div>
        </div>

        <div className="true-scale-slider-row">
          <button aria-label="Giảm tỷ lệ" onClick={() => stepDraft(-0.05)} type="button">
            <Minus size={15} />
          </button>
          <input
            aria-label="Thanh trượt hiệu chuẩn px trên mm"
            max={MAX_PX_PER_MM}
            min={MIN_PX_PER_MM}
            onChange={(event) => setDraftScale(clampPxPerMm(event.target.value))}
            step="0.01"
            type="range"
            value={draftScale}
          />
          <button aria-label="Tăng tỷ lệ" onClick={() => stepDraft(0.05)} type="button">
            <Plus size={15} />
          </button>
          <output className="true-scale-slider-readout">
            {draftScale.toFixed(2)} px/mm ({ppi} PPI)
          </output>
        </div>

        <div className="true-scale-dialog-actions">
          <button className="true-scale-btn-primary" onClick={() => applyScale(draftScale)} type="button">
            Lưu hiệu chuẩn
          </button>
          <button className="true-scale-btn-secondary" onClick={() => setDraftScale(DEFAULT_PX_PER_MM)} type="button">
            <RotateCcw size={14} aria-hidden="true" />
            <span>Đặt lại mặc định</span>
          </button>
          <button className="true-scale-btn-ghost" onClick={closeCalibration} type="button">
            Đóng
          </button>
        </div>
      </dialog>
    </section>
  )
}
