import { useState } from 'react'
import { ChevronDown } from 'lucide-react'
import ProductReviewsSection from './ProductReviewsSection'
import ProductVideoReview from './ProductVideoReview'
import SpecTooltip from './SpecTooltip'

function ProductSpecsSection({ onReviewsChanged, product }) {
  const [expanded, setExpanded] = useState(true)
  const visibleGroups = expanded ? product.specGroups : product.specGroups.slice(0, 2)

  return (
    <>
      <section className="detail-lower-grid">
        <div className="detail-card-panel">
          <div className="detail-panel-header">
            <div>
              <h2>Thông số kỹ thuật chi tiết</h2>
              <p>Cập nhật theo chuẩn dữ liệu sản phẩm & biến thể thực tế</p>
            </div>
            <span className="detail-popper-hint">Popper.js · Nhấn ⓘ để giải thích</span>
          </div>

          <div className="detail-specs-groups">
            {visibleGroups.map((group) => (
              <div className="detail-spec-group" key={group.title}>
                <h3>{group.title}</h3>
                <div className="detail-spec-table">
                  {group.rows.map((row) => (
                    <div className="detail-spec-row-wrap" key={row.key}>
                      <div className="detail-spec-row">
                        <div className="detail-spec-label">
                          <span>{row.label}</span>
                          {row.tooltip && (
                            <SpecTooltip label={row.label} text={row.tooltip} />
                          )}
                        </div>
                        <div className="detail-spec-value">{row.value}</div>
                      </div>
                    </div>
                  ))}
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
                <p>
                  {product.brandName} · {product.categoryName}
                </p>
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

          <ProductVideoReview product={product} />
        </div>
      </section>

      <ProductReviewsSection onReviewsChanged={onReviewsChanged} product={product} />
    </>
  )
}

export default ProductSpecsSection
