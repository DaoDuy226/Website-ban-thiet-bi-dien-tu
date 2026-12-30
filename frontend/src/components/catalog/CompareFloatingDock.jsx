import { ArrowLeftRight, ArrowRight, X } from 'lucide-react'

function CompareFloatingDock({ items, onClear, onCompareNow, onRemove }) {
  if (!items.length) return null

  return (
    <div aria-label="Thanh chọn so sánh sản phẩm" className="compare-dock-wrap" role="region">
      <div className="compare-dock">
        <div className="compare-dock-left">
          <div className="compare-dock-title">
            <ArrowLeftRight size={16} />
            <span>Đang chọn so sánh ({items.length}/4):</span>
          </div>

          <div className="compare-dock-chips">
            {items.map((item) => {
              const label = item.name || `Sản phẩm #${item.id}`
              return (
                <span className="compare-dock-chip" key={item.id}>
                  <span>{label}</span>
                  <button
                    aria-label={`Bỏ ${label} khỏi so sánh`}
                    onClick={() => onRemove(item.id)}
                    type="button"
                  >
                    <X size={13} />
                  </button>
                </span>
              )
            })}
          </div>
        </div>

        <div className="compare-dock-actions">
          <button className="compare-clear-btn" onClick={onClear} type="button">
            Xóa hết
          </button>
          <button
            className="compare-go-btn"
            disabled={items.length < 2}
            onClick={onCompareNow}
            title={items.length < 2 ? 'Chọn ít nhất 2 sản phẩm để so sánh' : 'Mở bảng so sánh'}
            type="button"
          >
            <span>So sánh ngay</span>
            <ArrowRight size={15} />
          </button>
        </div>
      </div>
    </div>
  )
}

export default CompareFloatingDock
