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
  fetchCatalogFromApi,
  fetchCatalogOptions,
} from '../services/catalogService'
import '../styles/catalog.css'

const WISHLIST_KEY = 'mach_wishlist'
const COMPARE_KEY = 'mach_compare'
const emptyResults = { items: [], facets: { categories: {}, brands: {} }, totalItems: 0, startIndex: 0, endIndex: 0 }

function readStoredList(key) {
  try {
    const raw = localStorage.getItem(key)
    const parsed = raw ? JSON.parse(raw) : []
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

function CatalogPage() {
  const { categorySlug } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const gridTopRef = useRef(null)

  const [mobileFilterOpen, setMobileFilterOpen] = useState(false)
  const [wishlist, setWishlist] = useState(() => readStoredList(WISHLIST_KEY))
  const [compareItems, setCompareItems] = useState(() => readStoredList(COMPARE_KEY))
  const [toastMessage, setToastMessage] = useState('')
  const toastTimerRef = useRef(null)

  const filters = useMemo(
    () => parseCatalogSearchParams(searchParams, categorySlug),
    [searchParams, categorySlug],
  )

  const [catalog, setCatalog] = useState(null)
  const [options, setOptions] = useState({ categories: [], brands: [] })
  const [optionsFailed, setOptionsFailed] = useState(false)
  const [retry, setRetry] = useState(0)
  const currentCatalog = catalog?.filters === filters && catalog.retry === retry ? catalog : null
  const result = currentCatalog?.result ?? emptyResults

  useEffect(() => {
    const controller = new AbortController()
    fetchCatalogFromApi(filters, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setCatalog({ filters, retry, result })
      })
      .catch(() => {
        if (!controller.signal.aborted) setCatalog({ filters, retry, failed: true })
      })
    return () => controller.abort()
  }, [filters, retry])

  useEffect(() => {
    const controller = new AbortController()
    fetchCatalogOptions(controller.signal)
      .then((items) => {
        if (controller.signal.aborted) return
        setOptions(items)
        setOptionsFailed(false)
      })
      .catch(() => {
        if (!controller.signal.aborted) setOptionsFailed(true)
      })
    return () => controller.abort()
  }, [retry])

  useEffect(() => {
    try {
      localStorage.setItem(WISHLIST_KEY, JSON.stringify(wishlist))
    } catch {
      // Bỏ qua nếu trình duyệt chặn storage
    }
  }, [wishlist])

  useEffect(() => {
    try {
      localStorage.setItem(COMPARE_KEY, JSON.stringify(compareItems))
    } catch {
      // Bỏ qua nếu trình duyệt chặn storage
    }
  }, [compareItems])

  useEffect(() => {
    return () => {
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
    const exists = wishlist.some((item) => item.id === product.id)
    if (exists) {
      setWishlist((prev) => prev.filter((item) => item.id !== product.id))
      showToast(`Đã bỏ “${product.name}” khỏi yêu thích`)
    } else {
      setWishlist((prev) => [
        { id: product.id, name: product.name, slug: product.slug },
        ...prev,
      ])
      showToast(`Đã lưu “${product.name}” vào yêu thích`)
    }
  }

  function handleToggleCompare(product) {
    const exists = compareItems.some((item) => item.id === product.id)
    if (exists) {
      setCompareItems((prev) => prev.filter((item) => item.id !== product.id))
      showToast(`Đã bỏ “${product.name}” khỏi so sánh`)
      return
    }
    if (compareItems.length >= 4) {
      showToast('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.')
      return
    }
    setCompareItems((prev) => [
      ...prev,
      { id: product.id, name: product.name, slug: product.slug },
    ])
    showToast(`Đã thêm “${product.name}” vào so sánh (${compareItems.length + 1}/4)`)
  }

  function handleAddToCart(product, variant) {
    return outlet?.addToCart?.(product, variant)
  }

  function handleCompareNow() {
    showToast(
      `Đã lưu ${compareItems.length} sản phẩm để so sánh (Trang So sánh sẽ được kết nối ở bước tiếp theo).`,
    )
  }

  const wishlistIds = useMemo(() => new Set(wishlist.map((item) => item.id)), [wishlist])
  const compareIds = useMemo(() => new Set(compareItems.map((item) => item.id)), [compareItems])

  return (
    <div className="catalog-page">
      {outlet?.cartError && <p className="catalog-container" role="alert">{outlet.cartError}</p>}
      <CatalogHero
        activeCategory={filters.category}
        categories={options.categories}
        brandCount={options.brands.length}
        categoryCounts={result.facets.categories}
        onSelectCategory={handleSelectCategory}
        totalItems={result.totalItems}
      />

      <div className="catalog-container catalog-layout" ref={gridTopRef}>
        <CatalogFilterSidebar
          categories={options.categories}
          brands={options.brands}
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
            brands={options.brands}
            categories={options.categories}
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

          {(currentCatalog?.failed || optionsFailed) && (
            <div className="catalog-empty-state" role="alert">
              <p>Không thể tải đầy đủ danh mục sản phẩm.</p>
              <button className="catalog-empty-reset-btn" type="button" onClick={() => setRetry((value) => value + 1)}>Thử lại</button>
            </div>
          )}
          {!currentCatalog && <p role="status">Đang tải sản phẩm…</p>}
          {currentCatalog?.result && (result.items.length > 0 ? (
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
          ))}
        </div>
      </div>

      <CompareFloatingDock
        items={compareItems}
        onClear={() => setCompareItems([])}
        onCompareNow={handleCompareNow}
        onRemove={(id) => setCompareItems((prev) => prev.filter((item) => item.id !== id))}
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
