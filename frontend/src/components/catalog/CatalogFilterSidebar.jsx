import { useEffect, useRef, useState } from 'react'
import { Check, ChevronDown, RotateCcw, SlidersHorizontal, X } from 'lucide-react'
import {
  PRICE_BOUNDS,
  PRICE_PRESETS,
  SPEC_FILTER_GROUPS,
} from '../../data/catalogData'
import { formatVnd } from '../../utils/formatters'
import { useDialogFocus } from '../useDialogFocus'

function PriceDraftInput({ ariaLabel, label, max, min, onCommit, step, value }) {
  const [draft, setDraft] = useState(String(value))

  function commitValue() {
    if (draft.trim() === '') {
      setDraft(String(value))
      return
    }
    const parsed = Number(draft)
    if (!Number.isFinite(parsed)) {
      setDraft(String(value))
      return
    }
    const clamped = Math.min(Math.max(min, parsed), max)
    setDraft(String(clamped))
    if (clamped !== value) {
      onCommit(clamped)
    }
  }

  return (
    <label>
      <span>{label}</span>
      <input
        aria-label={ariaLabel}
        max={max}
        min={min}
        onBlur={commitValue}
        onChange={(event) => setDraft(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter') {
            event.preventDefault()
            commitValue()
          }
        }}
        step={step}
        type="number"
        value={draft}
      />
    </label>
  )
}

function FilterAccordion({ children, defaultOpen = true, title }) {
  const [open, setOpen] = useState(defaultOpen)

  return (
    <div className="filter-section">
      <button
        aria-expanded={open}
        className="filter-section-trigger"
        onClick={() => setOpen((prev) => !prev)}
        type="button"
      >
        <span>{title}</span>
        <ChevronDown className={open ? 'is-rotated' : ''} size={16} />
      </button>
      {open && <div className="filter-section-body">{children}</div>}
    </div>
  )
}

function CatalogFilterSidebar({
  brands,
  categories,
  facets,
  filters,
  isMobileOpen,
  onCloseMobile,
  onPriceChange,
  onResetAll,
  onSelectCategory,
  onToggleBrand,
  onToggleInStock,
  onToggleSpec,
  totalItems,
}) {
  const drawer = useRef(null)
  useDialogFocus(drawer, isMobileOpen)
  useEffect(() => {
    if (!isMobileOpen) return undefined
    function handleKeyDown(event) {
      if (event.key === 'Escape') {
        onCloseMobile()
      }
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [isMobileOpen, onCloseMobile])

  const minPercent =
    ((filters.minPrice - PRICE_BOUNDS.min) / (PRICE_BOUNDS.max - PRICE_BOUNDS.min)) * 100
  const maxPercent =
    ((filters.maxPrice - PRICE_BOUNDS.min) / (PRICE_BOUNDS.max - PRICE_BOUNDS.min)) * 100

  function handleMinInputChange(rawValue) {
    const num = Number(rawValue)
    if (!Number.isFinite(num)) return
    const clamped = Math.min(Math.max(PRICE_BOUNDS.min, num), filters.maxPrice)
    onPriceChange(clamped, filters.maxPrice)
  }

  function handleMaxInputChange(rawValue) {
    const num = Number(rawValue)
    if (!Number.isFinite(num)) return
    const clamped = Math.max(Math.min(PRICE_BOUNDS.max, num), filters.minPrice)
    onPriceChange(filters.minPrice, clamped)
  }

  const sidebarContent = (
    <div className="catalog-filter-card">
      <div className="filter-card-header">
        <div className="filter-card-title">
          <SlidersHorizontal size={17} />
          <h2>Bộ lọc sản phẩm</h2>
        </div>
        <div className="filter-card-header-actions">
          <button className="filter-reset-btn" onClick={onResetAll} type="button">
            <RotateCcw size={13} /> Đặt lại
          </button>
          {isMobileOpen && (
            <button
              aria-label="Đóng bộ lọc"
              className="filter-drawer-close"
              onClick={onCloseMobile}
              type="button"
            >
              <X size={18} />
            </button>
          )}
        </div>
      </div>

      <FilterAccordion title="Danh mục">
        <div className="filter-option-list">
          <button
            className={`filter-category-item ${filters.category === 'all' ? 'is-active' : ''}`}
            onClick={() => onSelectCategory('all')}
            type="button"
          >
            <span>Tất cả sản phẩm</span>
            <small>{facets.categories.all ?? 0}</small>
          </button>
          {categories.map((category) => (
            <button
              className={`filter-category-item ${filters.category === category.slug ? 'is-active' : ''}`}
              key={category.slug}
              onClick={() => onSelectCategory(category.slug)}
              type="button"
            >
              <span>{category.name}</span>
              <small>{facets.categories[category.slug] ?? 0}</small>
            </button>
          ))}
        </div>
      </FilterAccordion>

      <FilterAccordion title="Thương hiệu">
        <div className="filter-option-list">
          {brands.map((brand) => {
            const checked = filters.brands.includes(brand.slug)
            const count = facets.brands[brand.slug] ?? 0
            return (
              <label className={`filter-check-row ${checked ? 'is-checked' : ''}`} key={brand.slug}>
                <span className="filter-check-left">
                  <input
                    checked={checked}
                    className="visually-hidden"
                    onChange={() => onToggleBrand(brand.slug)}
                    type="checkbox"
                  />
                  <span aria-hidden="true" className={`custom-checkbox ${checked ? 'is-checked' : ''}`}>
                    {checked && <Check size={12} strokeWidth={3} />}
                  </span>
                  <span>{brand.name}</span>
                </span>
                <small>({count})</small>
              </label>
            )
          })}
        </div>
      </FilterAccordion>

      <FilterAccordion title="Khoảng giá (VND)">
        <div className="price-filter-box">
          <div className="price-readout">
            <span>{formatVnd(filters.minPrice)}</span>
            <span>{formatVnd(filters.maxPrice)}</span>
          </div>

          <div className="dual-range-wrap">
            <div className="dual-range-track" />
            <div
              className="dual-range-fill"
              style={{ left: `${minPercent}%`, width: `${Math.max(0, maxPercent - minPercent)}%` }}
            />
            <input
              aria-label="Giá tối thiểu"
              className="dual-range-input"
              max={PRICE_BOUNDS.max}
              min={PRICE_BOUNDS.min}
              onChange={(event) => handleMinInputChange(event.target.value)}
              step={PRICE_BOUNDS.step}
              style={{ zIndex: filters.minPrice > PRICE_BOUNDS.max / 2 ? 4 : 3 }}
              type="range"
              value={filters.minPrice}
            />
            <input
              aria-label="Giá tối đa"
              className="dual-range-input"
              max={PRICE_BOUNDS.max}
              min={PRICE_BOUNDS.min}
              onChange={(event) => handleMaxInputChange(event.target.value)}
              step={PRICE_BOUNDS.step}
              style={{ zIndex: 3 }}
              type="range"
              value={filters.maxPrice}
            />
          </div>

          <div className="price-number-inputs">
            <PriceDraftInput
              ariaLabel="Nhập giá tối thiểu"
              key={`min-${filters.minPrice}`}
              label="Từ"
              max={filters.maxPrice}
              min={PRICE_BOUNDS.min}
              onCommit={(val) => onPriceChange(val, filters.maxPrice)}
              step={PRICE_BOUNDS.step}
              value={filters.minPrice}
            />
            <PriceDraftInput
              ariaLabel="Nhập giá tối đa"
              key={`max-${filters.maxPrice}`}
              label="Đến"
              max={PRICE_BOUNDS.max}
              min={filters.minPrice}
              onCommit={(val) => onPriceChange(filters.minPrice, val)}
              step={PRICE_BOUNDS.step}
              value={filters.maxPrice}
            />
          </div>

          <div className="price-presets-grid">
            {PRICE_PRESETS.map((preset) => {
              const isSelected =
                filters.minPrice === preset.min && filters.maxPrice === preset.max
              return (
                <button
                  className={`price-preset-chip ${isSelected ? 'is-active' : ''}`}
                  key={preset.id}
                  onClick={() =>
                    isSelected
                      ? onPriceChange(PRICE_BOUNDS.min, PRICE_BOUNDS.max)
                      : onPriceChange(preset.min, preset.max)
                  }
                  type="button"
                >
                  {preset.label}
                </button>
              )
            })}
          </div>
        </div>
      </FilterAccordion>

      <FilterAccordion title="Thông số kỹ thuật">
        <div className="spec-groups-stack">
          {SPEC_FILTER_GROUPS.map((group) => (
            <div className="spec-filter-group" key={group.key}>
              <span className="spec-group-label">{group.label}</span>
              <div className="spec-chip-wrap">
                {group.options.map((option) => {
                  const selected = filters[group.key].includes(option)
                  return (
                    <button
                      aria-pressed={selected}
                      className={`spec-chip ${selected ? 'is-active' : ''}`}
                      key={option}
                      onClick={() => onToggleSpec(group.key, option)}
                      type="button"
                    >
                      {option}
                    </button>
                  )
                })}
              </div>
            </div>
          ))}
        </div>
      </FilterAccordion>

      <div className="filter-stock-row">
        <label className="stock-switch-label">
          <span>Chỉ hiện sản phẩm còn hàng</span>
          <input
            checked={filters.inStock}
            onChange={onToggleInStock}
            type="checkbox"
          />
          <span aria-hidden="true" className={`stock-switch-track ${filters.inStock ? 'is-on' : ''}`}>
            <span className="stock-switch-thumb" />
          </span>
        </label>
      </div>

      {isMobileOpen && (
        <div className="filter-drawer-footer">
          <button className="drawer-apply-btn" onClick={onCloseMobile} type="button">
            Xem {totalItems} sản phẩm
          </button>
        </div>
      )}
    </div>
  )

  return (
    <>
      <aside aria-label="Bộ lọc tìm kiếm" className="catalog-sidebar-desktop">
        {sidebarContent}
      </aside>

      {isMobileOpen && (
        <div
          aria-label="Bộ lọc sản phẩm"
          aria-modal="true"
          className="catalog-drawer-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) onCloseMobile()
          }}
          role="dialog"
          ref={drawer}
          tabIndex={-1}
        >
          <div className="catalog-drawer-panel">{sidebarContent}</div>
        </div>
      )}
    </>
  )
}

export default CatalogFilterSidebar
