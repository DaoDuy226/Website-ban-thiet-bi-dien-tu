import { useEffect, useMemo, useRef, useState } from 'react'
import { RotateCcw, SearchX } from 'lucide-react'
import { toast } from 'react-toastify'
import { useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router-dom'
import CatalogFilterSidebar from '../components/catalog/CatalogFilterSidebar'
import CatalogHero from '../components/catalog/CatalogHero'
import CatalogPagination from '../components/catalog/CatalogPagination'
import CatalogProductCard from '../components/catalog/CatalogProductCard'
import CatalogToolbar from '../components/catalog/CatalogToolbar'
import CompareFloatingDock from '../components/catalog/CompareFloatingDock'
import ProductQuickViewModal from '../components/catalog/ProductQuickViewModal'
import { PRICE_BOUNDS } from '../data/catalogData'
import {
  buildCatalogApiQueryKey,
  buildCatalogSearchParams,
  getDefaultFilters,
  parseCatalogSearchParams,
  fetchCatalogFromApi,
  fetchCatalogOptions,
} from '../services/catalogService'
import '../styles/catalog.css'
import {
  clearCompareItems,
  getCompareItems,
  removeCompareItem,
  STORAGE_SYNC_EVENT,
  toggleCompareItem,
} from '../utils/productStorage'

const emptyResults = {
  items: [],
  facets: { categories: {}, brands: {} },
  totalItems: 0,
  startIndex: 0,
  endIndex: 0,
}

function CatalogPage() {
  const { categorySlug } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()
  const outlet = useOutletContext()
  const gridTopRef = useRef(null)

  const [mobileFilterOpen, setMobileFilterOpen] = useState(false)
  const [quickViewTarget, setQuickViewTarget] = useState(null)
  const [compareItems, setCompareItems] = useState(() => getCompareItems())

  const filters = useMemo(
    () => parseCatalogSearchParams(searchParams, categorySlug),
    [searchParams, categorySlug],
  )
  const apiQueryKey = useMemo(() => buildCatalogApiQueryKey(filters), [filters])
  const filtersRef = useRef(filters)
  useEffect(() => {
    filtersRef.current = filters
  }, [filters])

  const [catalog, setCatalog] = useState(null)
  const [options, setOptions] = useState({ categories: [], brands: [] })
  const [optionsFailed, setOptionsFailed] = useState(false)
  const [retry, setRetry] = useState(0)
  const currentCatalog = catalog?.apiQueryKey === apiQueryKey && catalog.retry === retry ? catalog : null
  const result = currentCatalog?.result ?? emptyResults

  useEffect(() => {
    const controller = new AbortController()
    fetchCatalogFromApi(filtersRef.current, controller.signal)
      .then((nextResult) => {
        if (!controller.signal.aborted) setCatalog({ apiQueryKey, retry, result: nextResult })
      })
      .catch(() => {
        if (!controller.signal.aborted) setCatalog({ apiQueryKey, retry, failed: true })
      })
    return () => controller.abort()
  }, [apiQueryKey, retry])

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
    function syncStorage() {
      setCompareItems(getCompareItems())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncStorage)
    return () => {
      window.removeEventListener(STORAGE_SYNC_EVENT, syncStorage)
    }
  }, [])

  function commitFilters(nextFilters, options = {}) {
    const { scrollToTop = false, replace = false } = options
    const targetCategory = nextFilters.category || 'all'
    const isCategoryRoute = Boolean(categorySlug)

    if (isCategoryRoute && targetCategory !== categorySlug) {
      const qs = buildCatalogSearchParams(nextFilters, targetCategory !== 'all').toString()
      const basePath = targetCategory === 'all' ? '/products' : `/categories/${targetCategory}`
      navigate(qs ? `${basePath}?${qs}` : basePath, { replace })
    } else {
      const params = buildCatalogSearchParams(nextFilters, isCategoryRoute)
      setSearchParams(params, { replace })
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

  function handlePriceChange(minPrice, maxPrice, options = {}) {
    commitFilters({ ...filters, minPrice, maxPrice, page: 1 }, options)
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
    return outlet.wishlist.toggle(product.id)
  }

  function handleToggleCompare(product) {
    const res = toggleCompareItem(product)
    setCompareItems(res.items)
    if (res.limitReached) {
      toast.warn('Chỉ có thể so sánh tối đa 4 sản phẩm cùng lúc.', { toastId: 'compare-limit' })
      return
    }
    toast.info(
      res.added
        ? `Đã thêm “${product.name}” vào so sánh (${res.items.length}/4)`
        : `Đã bỏ “${product.name}” khỏi so sánh`,
      { toastId: `compare-${product.id}` },
    )
  }

  function handleAddToCart(product, variant, image, quantity = 1) {
    return outlet?.addToCart?.(product, variant, image, { quantity })
  }

  function handleOpenQuickView(product, activeVariant) {
    setQuickViewTarget({
      ...product,
      defaultVariant: activeVariant || product.defaultVariant || product.variants[0],
    })
  }

  function handleCompareNow() {
    navigate('/compare')
  }

  const wishlistIds = useMemo(() => new Set(outlet.wishlist.entries.map((item) => item.id)), [outlet.wishlist.entries])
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
                    cartBusy={Boolean(outlet?.cartBusy)}
                    cartItems={outlet?.cartItems}
                    index={index}
                    isCompared={compareIds.has(product.id)}
                    isWishlisted={wishlistIds.has(product.id)}
                    wishlistBusy={outlet.wishlist.busy || outlet.wishlist.loading}
                    key={`${product.id}-${product.defaultVariant?.id}-${result.page}-${filters.sort}`}
                    onAddToCart={handleAddToCart}
                    onQuickView={handleOpenQuickView}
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
        onClear={() => setCompareItems(clearCompareItems())}
        onCompareNow={handleCompareNow}
        onRemove={(id) => setCompareItems(removeCompareItem(id))}
      />

      {quickViewTarget && (
        <ProductQuickViewModal
          cartBusy={Boolean(outlet?.cartBusy)}
          cartItems={outlet?.cartItems}
          isCompared={compareIds.has(quickViewTarget.id)}
          isWishlisted={wishlistIds.has(quickViewTarget.id)}
          key={`${quickViewTarget.id}-${quickViewTarget.defaultVariant?.id}`}
          onAddToCart={handleAddToCart}
          onClose={() => setQuickViewTarget(null)}
          onToggleCompare={handleToggleCompare}
          onToggleWishlist={handleToggleWishlist}
          product={quickViewTarget}
          wishlistBusy={outlet.wishlist.busy || outlet.wishlist.loading}
        />
      )}
    </div>
  )
}

export default CatalogPage
