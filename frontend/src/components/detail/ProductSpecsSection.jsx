import { useState } from 'react'
import { ChevronDown, Info, MessageSquareText, PlayCircle, Star } from 'lucide-react'

function ProductSpecsSection({ product }) {
  const [expanded, setExpanded] = useState(true)
  const [activeTipKey, setActiveTipKey] = useState(null)

  const visibleGroups = expanded ? product.specGroups : product.specGroups.slice(0, 2)

  return (
    <section className="detail-lower-grid">
      <div className="detail-card-panel">
        <div className="detail-panel-header">
          <div>
            <h2>Thông số kỹ thuật chi tiết</h2>
            <p>Cập nhật theo chuẩn dữ liệu sản phẩm & biến thể thực tế</p>
          </div>
          <span className="detail-popper-hint">Nhấn ⓘ để xem giải thích</span>
        </div>

        <div className="detail-specs-groups">
          {visibleGroups.map((group) => (
            <div className="detail-spec-group" key={group.title}>
              <h3>{group.title}</h3>
              <div className="detail-spec-table">
                {group.rows.map((row) => {
                  const tipOpen = activeTipKey === row.key
                  return (
                    <div className="detail-spec-row-wrap" key={row.key}>
                      <div className="detail-spec-row">
                        <div className="detail-spec-label">
                          <span>{row.label}</span>
                          {row.tooltip && (
                            <button
                              aria-expanded={tipOpen}
                              aria-label={`Giải thích ${row.label}`}
                              className={`spec-info-trigger ${tipOpen ? 'is-open' : ''}`}
                              onClick={() => setActiveTipKey(tipOpen ? null : row.key)}
                              type="button"
                            >
                              <Info size={14} />
                            </button>
                          )}
                        </div>
                        <div className="detail-spec-value">{row.value}</div>
                      </div>
                      {tipOpen && row.tooltip && (
                        <div className="detail-spec-tooltip" role="note">
                          {row.tooltip}
                        </div>
                      )}
                    </div>
                  )
                })}
              </div>
            </div>
          ))}
        </div>

        <button
          className="detail-specs-toggle-btn"
          onClick={() => setExpanded((prev) => !prev)}
          type="button"
        >
          <span>{expanded ? 'Thu gọn bảng thông số' : 'Xem đầy đủ thông số'}</span>
          <ChevronDown className={expanded ? 'is-rotated' : ''} size={16} />
        </button>
      </div>

      <div className="detail-side-stack">
        <div className="detail-card-panel">
          <div className="detail-panel-header">
            <div>
              <h2>Tổng quan nổi bật</h2>
              <p>{product.brandName} · {product.categoryName}</p>
            </div>
          </div>
          <p className="detail-full-desc">{product.fullDescription}</p>
          {product.highlights && product.highlights.length > 0 && (
            <div className="detail-highlight-tags">
              {product.highlights.map((tag) => (
                <span key={tag}>{tag}</span>
              ))}
            </div>
          )}
        </div>

        <div className="detail-card-panel detail-upcoming-card">
          <div className="detail-panel-header">
            <div>
              <h2>Đánh giá & Video Review</h2>
              <p>Điểm đánh giá trung bình từ {product.reviewCount} khách hàng</p>
            </div>
            <div className="detail-rating-pill">
              <Star fill="currentColor" size={14} />
              <strong>{product.rating} / 5</strong>
            </div>
          </div>

          <div className="detail-upcoming-grid">
            <div className="detail-upcoming-box">
              <PlayCircle size={20} />
              <div>
                <strong>Video Review sản phẩm</strong>
                <span>Trình phát VideoJS sẽ được tích hợp ở mốc ngày 18/12.</span>
              </div>
            </div>
            <div className="detail-upcoming-box">
              <MessageSquareText size={20} />
              <div>
                <strong>Bình luận & Đánh giá</strong>
                <span>Chức năng gửi đánh giá sẽ kết nối API đánh giá ở mốc ngày 18/12.</span>
              </div>
            </div>
          </div>
        </div>
      </div>
    </section>
  )
}

export default ProductSpecsSection
