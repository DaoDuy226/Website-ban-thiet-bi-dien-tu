import { useEffect, useMemo, useRef, useState } from 'react'
import debounce from 'lodash/debounce'
import { ArrowRight, Clock, Search, Sparkles, X } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import { fetchSearchSuggestions } from '../services/productDetailService'
import { formatVnd } from '../utils/formatters'
import { PRODUCT_FALLBACK_SVG } from '../utils/productFallback'
import {
  addRecentSearch,
  clearRecentSearches,
  getRecentSearches,
  STORAGE_SYNC_EVENT,
} from '../utils/productStorage'

const QUICK_POPULAR_TERMS = ['iPhone 16', 'MacBook', 'Galaxy S25 Ultra', '120Hz']

function SmartSearchBox({ onNavigateDone }) {
  const navigate = useNavigate()
  const wrapRef = useRef(null)
  const [inputValue, setInputValue] = useState('')
  const [debouncedQuery, setDebouncedQuery] = useState('')
  const [isDebouncing, setIsDebouncing] = useState(false)
  const [suggestionsState, setSuggestionsState] = useState(null)
  const [isOpen, setIsOpen] = useState(false)
  const [activeIndex, setActiveIndex] = useState(-1)
  const [recentSearches, setRecentSearches] = useState(() => getRecentSearches())
  const [failedImages, setFailedImages] = useState(() => new Set())

  const debouncedApplyQuery = useMemo(
    () =>
      debounce((nextValue) => {
        setDebouncedQuery(nextValue)
        setIsDebouncing(false)
        setActiveIndex(-1)
      }, 300),
    [],
  )

  useEffect(() => {
    return () => {
      debouncedApplyQuery.cancel()
    }
  }, [debouncedApplyQuery])

  const trimmedDebounced = debouncedQuery.trim()

  useEffect(() => {
    if (!trimmedDebounced) return undefined
    const controller = new AbortController()
    fetchSearchSuggestions(trimmedDebounced, 5, controller.signal)
      .then((res) => {
        if (controller.signal.aborted) return
        setSuggestionsState({
          query: trimmedDebounced,
          items: res.items,
          totalMatches: res.totalMatches,
          failed: false,
        })
      })
      .catch((error) => {
        if (controller.signal.aborted || error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED') {
          return
        }
        setSuggestionsState({ query: trimmedDebounced, items: [], totalMatches: 0, failed: true })
      })
    return () => controller.abort()
  }, [trimmedDebounced])

  useEffect(() => {
    function syncRecent() {
      setRecentSearches(getRecentSearches())
    }
    window.addEventListener(STORAGE_SYNC_EVENT, syncRecent)
    return () => window.removeEventListener(STORAGE_SYNC_EVENT, syncRecent)
  }, [])

  useEffect(() => {
    function handleOutsideMouseDown(event) {
      if (wrapRef.current && !wrapRef.current.contains(event.target)) {
        setIsOpen(false)
      }
    }
    document.addEventListener('mousedown', handleOutsideMouseDown)
    return () => document.removeEventListener('mousedown', handleOutsideMouseDown)
  }, [])

  const currentSuggestions =
    trimmedDebounced && suggestionsState?.query === trimmedDebounced ? suggestionsState : null
  const isSearching = isDebouncing || (Boolean(trimmedDebounced) && !currentSuggestions)
  const suggestions = currentSuggestions ?? { items: [], totalMatches: 0 }

  const trimmedInput = inputValue.trim()
  const showResultsPanel = Boolean(trimmedInput)
  const shouldShowDropdown =
    isOpen && (showResultsPanel || recentSearches.length > 0 || QUICK_POPULAR_TERMS.length > 0)

  function handleInputChange(event) {
    const value = event.target.value
    setInputValue(value)
    setIsOpen(true)
    if (value.trim()) {
      setIsDebouncing(true)
    } else {
      setIsDebouncing(false)
      setDebouncedQuery('')
    }
    debouncedApplyQuery(value)
  }

  function handleClearInput() {
    debouncedApplyQuery.cancel()
    setInputValue('')
    setDebouncedQuery('')
    setIsDebouncing(false)
    setActiveIndex(-1)
  }

  function navigateToCatalogSearch(term) {
    const clean = term.trim()
    if (clean) {
      setRecentSearches(addRecentSearch(clean))
      navigate(`/products?q=${encodeURIComponent(clean)}`)
    } else {
      navigate('/products')
    }
    setIsOpen(false)
    onNavigateDone?.()
  }

  function navigateToProduct(product) {
    debouncedApplyQuery.cancel()
    setIsDebouncing(false)
    setRecentSearches(addRecentSearch(product.name))
    setIsOpen(false)
    onNavigateDone?.()
    navigate(`/products/${product.slug}`)
  }

  function handleSubmit(event) {
    event.preventDefault()
    if (showResultsPanel && activeIndex >= 0 && suggestions.items[activeIndex]) {
      navigateToProduct(suggestions.items[activeIndex])
      return
    }
    debouncedApplyQuery.cancel()
    setIsDebouncing(false)
    setDebouncedQuery(inputValue)
    navigateToCatalogSearch(inputValue)
  }

  function handleKeyDown(event) {
    if (event.key === 'Escape') {
      setIsOpen(false)
      return
    }
    if (!shouldShowDropdown || !showResultsPanel || suggestions.items.length === 0) return

    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setActiveIndex((prev) => (prev + 1) % suggestions.items.length)
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActiveIndex((prev) => (prev <= 0 ? suggestions.items.length - 1 : prev - 1))
    }
  }

  return (
    <div className="smart-search-wrap" ref={wrapRef}>
      <form className="search-box" onSubmit={handleSubmit} role="search">
        <Search size={19} />
        <input
          aria-autocomplete="list"
          aria-expanded={shouldShowDropdown}
          aria-label="Tìm sản phẩm"
          onChange={handleInputChange}
          onFocus={() => setIsOpen(true)}
          onKeyDown={handleKeyDown}
          placeholder="Bạn đang tìm gì hôm nay?"
          value={inputValue}
        />
        {inputValue && (
          <button
            aria-label="Xóa từ khóa tìm kiếm"
            className="search-clear-btn"
            onClick={handleClearInput}
            type="button"
          >
            <X size={15} />
          </button>
        )}
        <button className="search-submit-btn" type="submit">
          Tìm kiếm
        </button>
      </form>

      {shouldShowDropdown && (
        <div
          aria-label="Gợi ý tìm kiếm"
          className="smart-search-dropdown"
          role="region"
        >
          {showResultsPanel ? (
            <>
              <div className="smart-search-head">
                <span>
                  {isSearching
                    ? 'Đang tìm gợi ý tức thì…'
                    : `Gợi ý cho “${trimmedDebounced || trimmedInput}”`}
                </span>
              </div>

              {isSearching ? (
                <div className="smart-search-skeleton">
                  <div className="skeleton-row" />
                  <div className="skeleton-row" />
                  <div className="skeleton-row" />
                </div>
              ) : suggestions.items.length > 0 ? (
                <>
                  <ul className="smart-suggestion-list" role="listbox">
                    {suggestions.items.map((item, idx) => {
                      const imgUrl = failedImages.has(item.id)
                        ? PRODUCT_FALLBACK_SVG
                        : item.thumbnailUrl
                      const variantLabel = item.defaultVariant?.storage || item.defaultVariant?.name
                      const suggestionPrice = item.defaultVariant?.price ?? item.minPrice ?? 0
                      const active = idx === activeIndex
                      return (
                        <li key={item.id} role="option" aria-selected={active}>
                          <button
                            className={`smart-suggestion-item ${active ? 'is-active' : ''}`}
                            onClick={() => navigateToProduct(item)}
                            type="button"
                          >
                            <img
                              alt={item.name}
                              onError={() =>
                                setFailedImages((prev) => new Set(prev).add(item.id))
                              }
                              src={imgUrl}
                            />
                            <div className="smart-suggestion-info">
                              <strong>{item.name}</strong>
                              <span>
                                {item.brandName} · {item.categoryName}
                                {variantLabel ? ` · ${variantLabel}` : ''}
                              </span>
                            </div>
                            <div className="smart-suggestion-price">
                              <strong>{formatVnd(suggestionPrice)}</strong>
                              {item.discountPercent > 0 && (
                                <small>-{item.discountPercent}%</small>
                              )}
                            </div>
                          </button>
                        </li>
                      )
                    })}
                  </ul>

                  <button
                    className="smart-search-all-btn"
                    onClick={() => navigateToCatalogSearch(inputValue)}
                    type="button"
                  >
                    <span>
                      Xem tất cả {suggestions.totalMatches} kết quả cho “{trimmedInput}”
                    </span>
                    <ArrowRight size={14} />
                  </button>
                </>
              ) : suggestions.failed ? (
                <div className="smart-search-empty" role="alert">
                  <p>Không thể kết nối máy chủ tìm kiếm.</p>
                  <button
                    className="smart-search-all-btn"
                    onClick={() => navigateToCatalogSearch(inputValue)}
                    type="button"
                  >
                    <span>Mở trang danh mục sản phẩm</span>
                    <ArrowRight size={14} />
                  </button>
                </div>
              ) : (
                <div className="smart-search-empty">
                  <p>Không thấy sản phẩm khớp “{trimmedInput}”.</p>
                  <button
                    className="smart-search-all-btn"
                    onClick={() => navigateToCatalogSearch('')}
                    type="button"
                  >
                    <span>Mở toàn bộ danh mục sản phẩm</span>
                    <ArrowRight size={14} />
                  </button>
                </div>
              )}
            </>
          ) : (
            <div className="smart-search-idle">
              {recentSearches.length > 0 && (
                <div className="smart-chips-section">
                  <div className="smart-section-head">
                    <span>
                      <Clock size={13} /> Tìm kiếm gần đây
                    </span>
                    <button
                      className="smart-clear-history"
                      onClick={() => setRecentSearches(clearRecentSearches())}
                      type="button"
                    >
                      Xóa lịch sử
                    </button>
                  </div>
                  <div className="smart-chips-wrap">
                    {recentSearches.map((term) => (
                      <button
                        className="smart-term-chip"
                        key={term}
                        onClick={() => {
                          debouncedApplyQuery.cancel()
                          setIsDebouncing(false)
                          setInputValue(term)
                          setDebouncedQuery(term)
                          navigateToCatalogSearch(term)
                        }}
                        type="button"
                      >
                        {term}
                      </button>
                    ))}
                  </div>
                </div>
              )}

              <div className="smart-chips-section">
                <div className="smart-section-head">
                  <span>
                    <Sparkles size={13} /> Từ khóa phổ biến
                  </span>
                </div>
                <div className="smart-chips-wrap">
                  {QUICK_POPULAR_TERMS.map((term) => (
                    <button
                      className="smart-term-chip is-popular"
                      key={term}
                      onClick={() => {
                        debouncedApplyQuery.cancel()
                        setIsDebouncing(false)
                        setInputValue(term)
                        setDebouncedQuery(term)
                        navigateToCatalogSearch(term)
                      }}
                      type="button"
                    >
                      {term}
                    </button>
                  ))}
                </div>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}

export default SmartSearchBox
