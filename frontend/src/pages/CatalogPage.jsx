import { useEffect, useMemo, useRef, useState } from 'react'
import { RotateCcw, SearchX } from 'lucide-react'
import { useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router-dom'
import CatalogFilterSidebar from '../components/catalog/CatalogFilterSidebar'
import CatalogHero from '../components/catalog/CatalogHero'
import CatalogPagination from '../components/catalog/CatalogPagination'
import CatalogProductCard from '../components/catalog/CatalogProductCard'
import CatalogToolbar from '../components/catalog/CatalogToolbar'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import { PRICE_BOUNDS } from '../data/catalogData'
import {
  buildCatalogSearchParams,
  getDefaultFilters,
  parseCatalogSearchParams,
  queryCatalogProducts,
} from '../services/catalogService'
import '../styles/catalog.css'
import {
  clearCompareItems,
  getCompareItems,
  getWishlistItems,
  removeCompareItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
  toggleWishlistItem,
} from '../utils/productStorage'

function CatalogPage() {
  const { categorySlug } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const gridTopRef = useRef(null)

  const [mobileFilterOpen, setMobileFilterOpen] = useState(false)
  const [wishlist, setWishlist] = useState(() => getWishlistItems())
  const [compareItems, setCompareItems] = useState(() => getCompareItems())
  const [toastMessage, setToastMessage] = useState('')
  const toastTimerRef = useRef(null)

  const filters = useMemo(
    () => parseCatalogSearchParams(searchParams, categorySlug),
    [searchParams, categorySlug],
  )

  const result = useMemo(() => queryCatalogProducts(filters), [filters])

  useEffect(() => {
    function syncStorage() {
      setWishlist(getWishlistItems())
      setCompareItems(getCompareItems())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncStorage)
    return () => {
      window.removeEventListener(STORAGE_SYNC_EVENT, syncStorage)
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current)
    }
  }, [])

  function showToast(message) {
    setToastMessage(message)
    if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current)
    toastTimerRef.current = window.setTimeout(() => setToastMessage(''), 2400)
  }

  function commitFilters(nextFilters, options = {}) {
    const { scrollToTop = false } = options
    const targetCategory = nextFilters.category || 'all'
    const isCategoryRoute = Boolean(categorySlug)

    if (isCategoryRoute && targetCategory !== categorySlug) {
      const qs = buildCatalogSearchParams(nextFilters, targetCategory !== 'all').toString()
      const basePath = targetCategory === 'all' ? '/products' : `/categories/${targetCategory}`
      navigate(qs ? `${basePath}?${qs}` : basePath)
    } else {
      const params = buildCatalogSearchParams(nextFilters, isCategoryRoute)
      setSearchParams(params)
    }

    if (scrollToTop && gridTopRef.current) {
      gridTopRef.current.scrollIntoView({ behavior: 'smooth', block: 'start' })
    }
  }

  function handleSelectCategory(slug) {
    commitFilters({ ...filters, category: slug, page: 1 })
  }

  function handleToggleBrand(brandSlug) {
    const exists = filters.brands.includes(brandSlug)
    const nextBrands = exists
      ? filters.brands.filter((item) => item !== brandSlug)
      : [...filters.brands, brandSlug]
    commitFilters({ ...filters, brands: nextBrands, page: 1 })
  }

  function handlePriceChange(minPrice, maxPrice) {
    commitFilters({ ...filters, minPrice, maxPrice, page: 1 })
  }

  function handleToggleSpec(groupKey, value) {
    const current = filters[groupKey] || []
    const exists = current.includes(value)
    const nextGroup = exists ? current.filter((item) => item !== value) : [...current, value]
    commitFilters({ ...filters, [groupKey]: nextGroup, page: 1 })
  }

  function handleToggleInStock() {
    commitFilters({ ...filters, inStock: !filters.inStock, page: 1 })
  }

  function handleSortChange(sortValue) {
    commitFilters({ ...filters, sort: sortValue, page: 1 })
  }

  function handleViewChange(viewMode) {
    commitFilters({ ...filters, view: viewMode })
  }

  function handlePageChange(nextPage) {
    commitFilters({ ...filters, page: nextPage }, { scrollToTop: true })
  }

  function handlePageSizeChange(nextSize) {
    commitFilters({ ...filters, pageSize: nextSize, page: 1 }, { scrollToTop: true })
  }

  function handleRemoveChip(chip) {
    if (chip.type === 'q') {
      commitFilters({ ...filters, q: '', page: 1 })
    } else if (chip.type === 'category') {
      commitFilters({ ...filters, category: 'all', page: 1 })
    } else if (chip.type === 'brand') {
      handleToggleBrand(chip.value)
    } else if (chip.type === 'price') {
      commitFilters({
        ...filters,
        minPrice: PRICE_BOUNDS.min,
        maxPrice: PRICE_BOUNDS.max,
        page: 1,
      })
    } else if (chip.type === 'spec') {
      handleToggleSpec(chip.key, chip.value)
    } else if (chip.type === 'inStock') {
      commitFilters({ ...filters, inStock: false, page: 1 })
    }
  }

  function handleResetAll() {
    const resetState = {
      ...getDefaultFilters('all'),
      view: filters.view,
      pageSize: filters.pageSize,
    }
    if (categorySlug) {
      navigate('/products')
    } else {
      setSearchParams(buildCatalogSearchParams(resetState))
    }
    setMobileFilterOpen(false)
  }

  function handleToggleWishlist(product) {
    const res = toggleWishlistItem(product)
    setWishlist(res.items)
    showToast(
      res.added
        ? `Đã lưu “${product.name}” vào yêu thích`
        : `Đã bỏ “${product.name}” khỏi yêu thích`,
    )
  }

  function handleToggleCompare(product) {
    const res = toggleCompareItem(product)
    setCompareItems(res.items)
    if (res.limitReached) {
      showToast('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.')
      return
    }
    showToast(
      res.added
        ? `Đã thêm “${product.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${product.name}” khỏi so sánh`,
    )
  }

  function handleAddToCart(product, variant) {
    outlet?.addToCart?.()
    showToast(`Đã thêm ${product.name} (${variant.name}) vào giỏ hàng`)
  }

  function handleCompareNow() {
    navigate('/compare')
  }

  const wishlistIds = useMemo(() => new Set(wishlist.map((item) => item.id)), [wishlist])
  const compareIds = useMemo(() => new Set(compareItems.map((item) => item.id)), [compareItems])

  return (
    <div className="catalog-page">
      <CatalogHero
        activeCategory={filters.category}
        categoryCounts={result.facets.categories}
        onSelectCategory={handleSelectCategory}
        totalItems={result.totalItems}
      />

      <div className="catalog-container catalog-layout" ref={gridTopRef}>
        <CatalogFilterSidebar
          facets={result.facets}
          filters={filters}
          isMobileOpen={mobileFilterOpen}
          onCloseMobile={() => setMobileFilterOpen(false)}
          onPriceChange={handlePriceChange}
          onResetAll={handleResetAll}
          onSelectCategory={handleSelectCategory}
          onToggleBrand={handleToggleBrand}
          onToggleInStock={handleToggleInStock}
          onToggleSpec={handleToggleSpec}
          totalItems={result.totalItems}
        />

        <div className="catalog-main-col">
          <CatalogToolbar
            endIndex={result.endIndex}
            filters={filters}
            onClearAll={handleResetAll}
            onOpenMobileFilter={() => setMobileFilterOpen(true)}
            onRemoveChip={handleRemoveChip}
            onSortChange={handleSortChange}
            onViewChange={handleViewChange}
            startIndex={result.startIndex}
            totalItems={result.totalItems}
          />

          {result.items.length > 0 ? (
            <>
              <div
                className={`catalog-product-grid ${filters.view === 'list' ? 'is-list-view' : ''}`}
              >
                {result.items.map((product, index) => (
                  <CatalogProductCard
                    index={index}
                    isCompared={compareIds.has(product.id)}
                    isWishlisted={wishlistIds.has(product.id)}
                    key={`${product.id}-${product.defaultVariant?.id}-${result.page}-${filters.sort}`}
                    onAddToCart={handleAddToCart}
                    onToggleCompare={handleToggleCompare}
                    onToggleWishlist={handleToggleWishlist}
                    product={product}
                    viewMode={filters.view}
                  />
                ))}
              </div>

              <CatalogPagination
                onPageChange={handlePageChange}
                onPageSizeChange={handlePageSizeChange}
                page={result.page}
                pageSize={result.pageSize}
                totalItems={result.totalItems}
                totalPages={result.totalPages}
              />
            </>
          ) : (
            <div className="catalog-empty-state">
              <div className="catalog-empty-icon">
                <SearchX size={34} />
              </div>
              <h2>Không tìm thấy sản phẩm phù hợp</h2>
              <p>
                Thử nới rộng khoảng giá, bỏ bớt điều kiện thông số hoặc đặt lại bộ lọc để xem toàn
                bộ thiết bị hiện có.
              </p>
              <button className="catalog-empty-reset-btn" onClick={handleResetAll} type="button">
                <RotateCcw size={16} />
                <span>Đặt lại tất cả bộ lọc</span>
              </button>
            </div>
          )}
        </div>
      </div>

      <CompareFloatingDock
        items={compareItems}
        onClear={() => setCompareItems(clearCompareItems())}
        onCompareNow={handleCompareNow}
        onRemove={(id) => setCompareItems(removeCompareItem(id))}
      />

      {toastMessage && (
        <div aria-live="polite" className="catalog-toast" role="status">
          {toastMessage}
        </div>
      )}
    </div>
  )
}

export default CatalogPage
