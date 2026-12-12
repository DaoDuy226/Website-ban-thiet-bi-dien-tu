import { LayoutGrid, List, SlidersHorizontal, X } from 'lucide-react'
import {
  CATALOG_BRANDS,
  CATALOG_CATEGORIES,
  PRICE_BOUNDS,
  SORT_OPTIONS,
} from '../../data/catalogData'
import { formatCompactVnd } from '../../utils/formatters'

function CatalogToolbar({
  endIndex,
  filters,
  onClearAll,
  onOpenMobileFilter,
  onRemoveChip,
  onSortChange,
  onViewChange,
  startIndex,
  totalItems,
}) {
  const chips = []

  if (filters.q.trim()) {
    chips.push({ id: 'q', label: `Từ khóa: “${filters.q.trim()}”`, type: 'q' })
  }
  if (filters.category !== 'all') {
    const cat = CATALOG_CATEGORIES.find((item) => item.slug === filters.category)
    chips.push({ id: `cat-${filters.category}`, label: cat?.name || filters.category, type: 'category' })
  }
  for (const slug of filters.brands) {
    const brand = CATALOG_BRANDS.find((item) => item.slug === slug)
    chips.push({ id: `brand-${slug}`, label: brand?.name || slug, type: 'brand', value: slug })
  }
  if (filters.minPrice > PRICE_BOUNDS.min || filters.maxPrice < PRICE_BOUNDS.max) {
    chips.push({
      id: 'price',
      label: `Giá: ${formatCompactVnd(filters.minPrice)} – ${formatCompactVnd(filters.maxPrice)}`,
      type: 'price',
    })
  }
  for (const key of ['ram', 'storage', 'refreshRate', 'connectivity']) {
    for (const val of filters[key]) {
      chips.push({ id: `${key}-${val}`, label: val, type: 'spec', key, value: val })
    }
  }
  if (filters.inStock) {
    chips.push({ id: 'inStock', label: 'Chỉ còn hàng', type: 'inStock' })
  }

  return (
    <div className="catalog-toolbar-card">
      <div className="catalog-toolbar-top">
        <div className="catalog-toolbar-left">
          <button
            className="mobile-filter-trigger"
            onClick={onOpenMobileFilter}
            type="button"
          >
            <SlidersHorizontal size={15} />
            <span>Bộ lọc</span>
            {chips.length > 0 && <span className="mobile-filter-badge">{chips.length}</span>}
          </button>

          <p className="catalog-result-summary">
            {totalItems > 0 ? (
              <>
                Hiển thị <strong>{startIndex}–{endIndex}</strong> trong <strong>{totalItems}</strong> sản phẩm
              </>
            ) : (
              <>Không có sản phẩm phù hợp</>
            )}
          </p>
        </div>

        <div className="catalog-toolbar-right">
          <div aria-label="Sắp xếp sản phẩm" className="sort-pills-desktop">
            {SORT_OPTIONS.slice(0, 4).map((option) => (
              <button
                className={`sort-pill ${filters.sort === option.value ? 'is-active' : ''}`}
                key={option.value}
                onClick={() => onSortChange(option.value)}
                type="button"
              >
                {option.label}
              </button>
            ))}
          </div>

          <label className="sort-select-wrap">
            <span className="visually-hidden">Sắp xếp theo</span>
            <select
              aria-label="Sắp xếp sản phẩm"
              onChange={(event) => onSortChange(event.target.value)}
              value={filters.sort}
            >
              {SORT_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>

          <div aria-label="Chế độ hiển thị" className="view-mode-group" role="group">
            <button
              aria-label="Xem dạng lưới"
              aria-pressed={filters.view === 'grid'}
              className={`view-mode-btn ${filters.view === 'grid' ? 'is-active' : ''}`}
              onClick={() => onViewChange('grid')}
              type="button"
            >
              <LayoutGrid size={16} />
            </button>
            <button
              aria-label="Xem dạng danh sách"
              aria-pressed={filters.view === 'list'}
              className={`view-mode-btn ${filters.view === 'list' ? 'is-active' : ''}`}
              onClick={() => onViewChange('list')}
              type="button"
            >
              <List size={16} />
            </button>
          </div>
        </div>
      </div>

      {chips.length > 0 && (
        <div className="active-filter-chips">
          <span className="active-filter-label">Đang lọc:</span>
          {chips.map((chip) => (
            <button
              className="active-filter-chip"
              key={chip.id}
              onClick={() => onRemoveChip(chip)}
              type="button"
            >
              <span>{chip.label}</span>
              <X size={13} />
            </button>
          ))}
          <button className="clear-all-chips-btn" onClick={onClearAll} type="button">
            Xóa tất cả
          </button>
        </div>
      )}
    </div>
  )
}

export default CatalogToolbar
