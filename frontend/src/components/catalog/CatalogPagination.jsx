import { ChevronLeft, ChevronRight } from 'lucide-react'
import { PAGE_SIZE_OPTIONS } from '../../data/catalogData'

function buildPageList(currentPage, totalPages) {
  if (totalPages <= 7) {
    return Array.from({ length: totalPages }, (_, index) => index + 1)
  }

  const pages = [1]
  if (currentPage > 3) pages.push('ellipsis-left')

  const start = Math.max(2, currentPage - 1)
  const end = Math.min(totalPages - 1, currentPage + 1)
  for (let p = start; p <= end; p += 1) {
    pages.push(p)
  }

  if (currentPage < totalPages - 2) pages.push('ellipsis-right')
  pages.push(totalPages)
  return pages
}

function CatalogPagination({ onPageChange, onPageSizeChange, page, pageSize, totalItems, totalPages }) {
  if (totalItems === 0) return null

  const pages = buildPageList(page, totalPages)

  return (
    <nav aria-label="Phân trang sản phẩm" className="catalog-pagination-bar">
      <div className="pagination-size-control">
        <span>Hiển thị</span>
        <select
          aria-label="Số sản phẩm mỗi trang"
          onChange={(event) => onPageSizeChange(Number(event.target.value))}
          value={pageSize}
        >
          {PAGE_SIZE_OPTIONS.map((size) => (
            <option key={size} value={size}>
              {size} / trang
            </option>
          ))}
        </select>
      </div>

      <div className="pagination-buttons">
        <button
          className="pagination-nav-btn"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          type="button"
        >
          <ChevronLeft size={16} />
          <span>Trước</span>
        </button>

        {pages.map((item) =>
          typeof item === 'string' ? (
            <span className="pagination-ellipsis" key={item}>
              …
            </span>
          ) : (
            <button
              aria-current={item === page ? 'page' : undefined}
              className={`pagination-num-btn ${item === page ? 'is-active' : ''}`}
              key={item}
              onClick={() => onPageChange(item)}
              type="button"
            >
              {item}
            </button>
          ),
        )}

        <button
          className="pagination-nav-btn"
          disabled={page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          type="button"
        >
          <span>Sau</span>
          <ChevronRight size={16} />
        </button>
      </div>
    </nav>
  )
}

export default CatalogPagination
