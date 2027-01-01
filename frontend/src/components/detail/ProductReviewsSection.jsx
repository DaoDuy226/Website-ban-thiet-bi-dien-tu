import { useEffect, useMemo, useRef, useState } from 'react'
import { CheckCircle2, ChevronLeft, ChevronRight, Edit3, MessageSquareText, RefreshCw, Send, Star, Trash2 } from 'lucide-react'
import { Link } from 'react-router-dom'
import { toast } from 'react-toastify'
import { getAccessToken } from '../../api/client'
import {
  buildReviewSummary,
  createProductReview,
  deleteProductReview,
  loadProductReviews,
  REVIEWS_PAGE_SIZE,
  updateProductReview,
} from '../../services/reviewService'

const STAR_LABELS = {
  1: 'Rất tệ',
  2: 'Chưa hài lòng',
  3: 'Bình thường',
  4: 'Hài lòng',
  5: 'Rất hài lòng',
}

function formatReviewDate(iso) {
  if (!iso) return ''
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  return new Intl.DateTimeFormat('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(date)
}

function buildReviewPageNumbers(currentPage, totalPages) {
  if (totalPages <= 7) {
    return Array.from({ length: totalPages }, (_, idx) => idx + 1)
  }
  const unique = [...new Set([1, totalPages, currentPage - 1, currentPage, currentPage + 1])]
    .filter((num) => num >= 1 && num <= totalPages)
    .sort((a, b) => a - b)

  const result = []
  for (let idx = 0; idx < unique.length; idx += 1) {
    const pageNum = unique[idx]
    if (idx > 0 && pageNum - unique[idx - 1] > 1) {
      result.push(idx === 1 ? 'ellipsis-start' : 'ellipsis-end')
    }
    result.push(pageNum)
  }
  return result
}

function ProductReviewsSection({ onReviewsChanged, product }) {
  const [reviews, setReviews] = useState([])
  const [apiSummary, setApiSummary] = useState(null)
  const [source, setSource] = useState('api')
  const [myReview, setMyReview] = useState(null)
  const [canReview, setCanReview] = useState(false)
  const [errorMessage, setErrorMessage] = useState('')
  const [loading, setLoading] = useState(true)
  const [reloadTick, setReloadTick] = useState(0)
  const [ratingFilter, setRatingFilter] = useState(0)
  const [requestedPage, setRequestedPage] = useState(1)
  const [pagination, setPagination] = useState({
    page: 1,
    pageSize: REVIEWS_PAGE_SIZE,
    totalCount: 0,
    totalPages: 1,
  })
  const listTopRef = useRef(null)

  const [formRating, setFormRating] = useState(5)
  const [hoverRating, setHoverRating] = useState(0)
  const [comment, setComment] = useState('')
  const [editingId, setEditingId] = useState(null)
  const [confirmDeleteId, setConfirmDeleteId] = useState(null)
  const [submitting, setSubmitting] = useState(false)
  const notifyParentRef = useRef(false)

  useEffect(() => {
    const controller = new AbortController()
    loadProductReviews(
      product.id,
      { page: requestedPage, pageSize: REVIEWS_PAGE_SIZE, rating: ratingFilter },
      controller.signal,
    )
      .then((res) => {
        if (controller.signal.aborted) return
        setReviews(res.items)
        setPagination({
          page: res.page,
          pageSize: res.pageSize,
          totalCount: res.totalCount,
          totalPages: res.totalPages,
        })
        setMyReview(res.myReview)
        setApiSummary(res.source === 'api' ? res.summary || null : null)
        setSource(res.source)
        setCanReview(Boolean(res.canReview))
        setErrorMessage(res.errorMessage || '')
        setLoading(false)
        if (notifyParentRef.current && res.source === 'api' && res.summary) {
          notifyParentRef.current = false
          onReviewsChanged?.(res.summary)
        }
      })
      .catch((error) => {
        if (
          controller.signal.aborted ||
          error?.name === 'CanceledError' ||
          error?.code === 'ERR_CANCELED' ||
          error?.name === 'AbortError'
        ) {
          return
        }
        setSource('api-error')
        setErrorMessage(error?.message || 'Không thể tải đánh giá. Vui lòng thử lại.')
        setLoading(false)
      })
    return () => controller.abort()
  }, [product.id, requestedPage, ratingFilter, reloadTick, onReviewsChanged])

  function handleRetry() {
    setLoading(true)
    setErrorMessage('')
    setReloadTick((prev) => prev + 1)
  }

  function handleSelectRatingFilter(nextRating) {
    if (source === 'api-error') return
    if (nextRating === ratingFilter && pagination.page === 1 && requestedPage === 1) return
    setRatingFilter(nextRating)
    setRequestedPage(1)
    setLoading(true)
    setErrorMessage('')
  }

  function handlePageChange(nextPage) {
    if (loading || nextPage < 1 || nextPage > pagination.totalPages || nextPage === pagination.page) return
    setRequestedPage(nextPage)
    setLoading(true)
    setErrorMessage('')
    listTopRef.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  }

  const summary = useMemo(() => {
    if (source === 'api' && apiSummary) {
      const localFallback = buildReviewSummary(reviews)
      return {
        average: Number(apiSummary.average ?? localFallback.average),
        count: Number(apiSummary.count ?? apiSummary.totalCount ?? apiSummary.total ?? localFallback.count),
        distribution: apiSummary.distribution || localFallback.distribution,
      }
    }
    return buildReviewSummary(reviews)
  }, [apiSummary, reviews, source])
  const hasMyReview = Boolean(myReview) || reviews.some((item) => item.isMine)

  const visibleReviews = useMemo(() => {
    const own = myReview && { ...myReview, isMine: true }
    if (!own) return reviews
    const matchesFilter = !ratingFilter || Math.round(own.rating) === ratingFilter
    if (reviews.some((item) => item.id === own.id)) {
      return reviews.map((item) => (item.id === own.id ? own : item))
    }
    if (pagination.page === 1 && matchesFilter) {
      return [own, ...reviews]
    }
    return reviews
  }, [myReview, pagination.page, ratingFilter, reviews])

  const pageNumbers = useMemo(
    () => buildReviewPageNumbers(pagination.page, pagination.totalPages),
    [pagination.page, pagination.totalPages],
  )

  const displayStar = hoverRating || formRating

  async function handleSubmit(event) {
    event.preventDefault()
    if (submitting) return
    if (!comment.trim()) {
      toast.warn('Vui lòng nhập nhận xét về sản phẩm.', { toastId: 'review-empty' })
      return
    }
    setSubmitting(true)
    try {
      if (editingId) {
        await updateProductReview(editingId, {
          rating: formRating,
          comment,
        })
        setEditingId(null)
        setComment('')
        setFormRating(5)
        toast.success('Đã cập nhật đánh giá của bạn.', { toastId: 'review-updated' })
        notifyParentRef.current = true
        handleRetry()
      } else {
        await createProductReview(product.id, {
          rating: formRating,
          comment,
        })
        setComment('')
        setFormRating(5)
        setRatingFilter(0)
        setRequestedPage(1)
        toast.success('Cảm ơn bạn đã gửi đánh giá sản phẩm!', { toastId: 'review-created' })
        notifyParentRef.current = true
        handleRetry()
      }
    } catch (error) {
      toast.error(error.message || 'Không thể gửi đánh giá lúc này.')
    } finally {
      setSubmitting(false)
    }
  }

  function startEdit(review) {
    setEditingId(review.id)
    setFormRating(review.rating)
    setComment(review.comment || '')
  }

  async function handleDelete(reviewId) {
    if (submitting) return
    setSubmitting(true)
    try {
      await deleteProductReview(reviewId)
      setConfirmDeleteId(null)
      if (reviews.length === 1 && pagination.page > 1) {
        setRequestedPage(pagination.page - 1)
      }
      notifyParentRef.current = true
      handleRetry()
      if (editingId === reviewId) {
        setEditingId(null)
        setComment('')
        setFormRating(5)
      }
      toast.info('Đã xóa đánh giá của bạn.', { toastId: `review-del-${reviewId}` })
    } catch (error) {
      toast.error(error.message || 'Không thể xóa đánh giá.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <section className="detail-card-panel detail-reviews-section" id="reviews">
      <div className="detail-panel-header">
        <div>
          <h2>
            <MessageSquareText size={18} style={{ verticalAlign: '-3px', marginRight: '6px' }} />
            Đánh giá & Nhận xét khách hàng
          </h2>
          <p>
            {source === 'api-error'
              ? 'Không thể tải số liệu đánh giá'
              : `${summary.count} đánh giá cho ${product.name}`}
          </p>
        </div>
        <div className="detail-rating-pill">
          <Star fill="currentColor" size={14} />
          <strong>{source === 'api-error' ? '—' : `${summary.average} / 5`}</strong>
        </div>
      </div>

      <div className="reviews-overview-grid">
        <div className="reviews-score-box">
          <strong>{source === 'api-error' ? '—' : summary.average}</strong>
          <div className="detail-stars" aria-label={`Điểm trung bình ${summary.average} trên 5`}>
            {Array.from({ length: 5 }, (_, idx) => (
              <Star
                fill={idx < Math.round(summary.average) ? 'currentColor' : 'none'}
                key={idx}
                size={16}
              />
            ))}
          </div>
          <span>
            {source === 'api-error' ? 'Vui lòng thử tải lại' : `Dựa trên ${summary.count} nhận xét`}
          </span>
        </div>

        <div className="reviews-dist-list">
          {[5, 4, 3, 2, 1].map((star) => {
            const count = summary.distribution[star] || 0
            const pct = summary.count > 0 ? Math.round((count / summary.count) * 100) : 0
            return (
              <button
                className={`reviews-dist-row ${ratingFilter === star ? 'is-active' : ''}`}
                disabled={source === 'api-error'}
                key={star}
                onClick={() => handleSelectRatingFilter(ratingFilter === star ? 0 : star)}
                type="button"
              >
                <span className="reviews-dist-star">
                  {star} <Star fill="currentColor" size={12} />
                </span>
                <span className="reviews-dist-bar">
                  <span style={{ width: `${pct}%` }} />
                </span>
                <span className="reviews-dist-count">{count}</span>
              </button>
            )
          })}
        </div>

        {loading ? (
          <div className="reviews-form reviews-form-notice" role="status">
            <h3>Viết đánh giá của bạn</h3>
            <p>Đang tải danh sách và kiểm tra quyền đánh giá…</p>
          </div>
        ) : source === 'api-error' ? (
          <div className="reviews-form reviews-form-notice" role="alert">
            <h3>Không thể tải đánh giá</h3>
            <p>{errorMessage || 'Không thể kết nối máy chủ đánh giá lúc này.'}</p>
            <div className="reviews-form-actions">
              <button className="reviews-submit-btn" onClick={handleRetry} type="button">
                <RefreshCw size={14} />
                <span>Thử tải lại</span>
              </button>
            </div>
          </div>
        ) : !canReview && !editingId ? (
          <div className="reviews-form reviews-form-notice">
            <h3>Viết đánh giá của bạn</h3>
            {!getAccessToken() ? (
              <>
                <p>Vui lòng đăng nhập bằng tài khoản đã mua sản phẩm để gửi đánh giá.</p>
                <div className="reviews-form-actions">
                  <Link className="reviews-submit-btn" to="/login">
                    Đăng nhập để đánh giá
                  </Link>
                </div>
              </>
            ) : hasMyReview ? (
              <>
                <p>
                  Bạn đã gửi đánh giá cho sản phẩm này. Bạn có thể chỉnh sửa hoặc xóa đánh giá của mình bên dưới.
                </p>
                {myReview && (
                  <div className="reviews-form-actions">
                    <button
                      className="reviews-cancel-btn"
                      disabled={submitting || loading}
                      onClick={() => startEdit(myReview)}
                      type="button"
                    >
                      Chỉnh sửa
                    </button>
                    <button
                      className="reviews-cancel-btn"
                      disabled={submitting || loading}
                      onClick={() => handleDelete(myReview.id)}
                      type="button"
                    >
                      Xóa
                    </button>
                  </div>
                )}
              </>
            ) : (
              <p>
                Chỉ khách hàng đã mua và nhận sản phẩm thành công mới có thể gửi đánh giá.
              </p>
            )}
          </div>
        ) : (
          <form className="reviews-form" onSubmit={handleSubmit}>
            <h3>{editingId ? 'Chỉnh sửa đánh giá của bạn' : 'Viết đánh giá của bạn'}</h3>
            <div className="reviews-star-picker" role="radiogroup" aria-label="Chọn số sao">
              {[1, 2, 3, 4, 5].map((star) => (
                <button
                  aria-checked={formRating === star}
                  aria-label={`${star} sao - ${STAR_LABELS[star]}`}
                  className={`reviews-star-btn ${star <= displayStar ? 'is-filled' : ''}`}
                  key={star}
                  onClick={() => setFormRating(star)}
                  onMouseEnter={() => setHoverRating(star)}
                  onMouseLeave={() => setHoverRating(0)}
                  role="radio"
                  type="button"
                >
                  <Star fill={star <= displayStar ? 'currentColor' : 'none'} size={20} />
                </button>
              ))}
              <span className="reviews-star-label">{STAR_LABELS[displayStar]}</span>
            </div>

            <textarea
              aria-label="Nội dung đánh giá"
              className="reviews-textarea"
              maxLength={1000}
              onChange={(event) => setComment(event.target.value)}
              placeholder="Chia sẻ trải nghiệm thực tế về màn hình, hiệu năng, pin..."
              required
              rows={3}
              value={comment}
            />

            <div className="reviews-form-actions">
              <button className="reviews-submit-btn" disabled={submitting} type="submit">
                <Send size={14} />
                <span>{submitting ? 'Đang gửi…' : editingId ? 'Lưu chỉnh sửa' : 'Gửi đánh giá'}</span>
              </button>
              {editingId && (
                <button
                  className="reviews-cancel-btn"
                  onClick={() => {
                    setEditingId(null)
                    setComment('')
                    setFormRating(5)
                  }}
                  type="button"
                >
                  Hủy
                </button>
              )}
            </div>
          </form>
        )}
      </div>

      <div className="reviews-filter-bar" ref={listTopRef}>
        <button
          className={`reviews-filter-chip ${ratingFilter === 0 ? 'is-active' : ''}`}
          disabled={source === 'api-error'}
          onClick={() => handleSelectRatingFilter(0)}
          type="button"
        >
          Tất cả ({summary.count})
        </button>
        {[5, 4, 3, 2, 1].map((star) => (
          <button
            className={`reviews-filter-chip ${ratingFilter === star ? 'is-active' : ''}`}
            disabled={source === 'api-error'}
            key={star}
            onClick={() => handleSelectRatingFilter(star)}
            type="button"
          >
            {star} sao ({summary.distribution[star] || 0})
          </button>
        ))}
      </div>

      {loading ? (
        <p className="reviews-empty-note" role="status">
          Đang tải đánh giá sản phẩm…
        </p>
      ) : source === 'api-error' ? (
        <p className="reviews-empty-note" role="alert">
          {errorMessage || 'Không thể tải danh sách đánh giá từ máy chủ.'}
        </p>
      ) : visibleReviews.length === 0 ? (
        <p className="reviews-empty-note">
          {ratingFilter
            ? `Chưa có đánh giá nào ở mức ${ratingFilter} sao. Hãy chọn mức sao khác!`
            : 'Chưa có đánh giá nào cho sản phẩm này.'}
        </p>
      ) : (
        <ul className="reviews-list">
          {visibleReviews.map((review) => {
            const initials = (review.userName || 'K')
              .trim()
              .split(/\s+/)
              .slice(-2)
              .map((part) => part[0]?.toUpperCase())
              .join('')
            return (
              <li className="review-card" key={review.id}>
                <div className="review-card-head">
                  <div className="review-author">
                    <span className="review-avatar" aria-hidden="true">
                      {initials}
                    </span>
                    <div>
                      <strong>{review.userName}</strong>
                      <div className="review-meta-line">
                        {Boolean(review.verified) && (
                          <span className="review-verified">
                            <CheckCircle2 size={12} /> Đã mua tại cửa hàng
                          </span>
                        )}
                        <time dateTime={review.createdAt}>{formatReviewDate(review.createdAt)}</time>
                        {review.updatedAt && <span>(đã sửa)</span>}
                      </div>
                    </div>
                  </div>
                  <div className="review-head-right">
                    <div className="detail-stars" aria-label={`${review.rating} trên 5 sao`}>
                      {Array.from({ length: 5 }, (_, idx) => (
                        <Star fill={idx < review.rating ? 'currentColor' : 'none'} key={idx} size={13} />
                      ))}
                    </div>
                    {review.isMine && (
                      <div className="review-mine-actions">
                        {confirmDeleteId === review.id ? (
                          <>
                            <button
                              aria-label="Xác nhận xóa đánh giá"
                              className="text-danger"
                              disabled={submitting || loading}
                              onClick={() => handleDelete(review.id)}
                              type="button"
                            >
                              Xóa
                            </button>
                            <button
                              aria-label="Hủy xóa đánh giá"
                              disabled={submitting || loading}
                              onClick={() => setConfirmDeleteId(null)}
                              type="button"
                            >
                              Hủy
                            </button>
                          </>
                        ) : (
                          <>
                            <button
                              aria-label="Sửa đánh giá"
                              disabled={submitting || loading}
                              onClick={() => {
                                setConfirmDeleteId(null)
                                startEdit(review)
                              }}
                              type="button"
                            >
                              <Edit3 size={14} />
                            </button>
                            <button
                              aria-label="Xóa đánh giá"
                              disabled={submitting || loading}
                              onClick={() => setConfirmDeleteId(review.id)}
                              type="button"
                            >
                              <Trash2 size={14} />
                            </button>
                          </>
                        )}
                      </div>
                    )}
                  </div>
                </div>
                <p className="review-comment">{review.comment}</p>
              </li>
            )
          })}
        </ul>
      )}

      {!loading && source === 'api' && pagination.totalPages > 1 && (
        <nav aria-label="Phân trang đánh giá" className="reviews-pagination">
          <span className="reviews-pagination-info">
            Trang {pagination.page} / {pagination.totalPages} · {pagination.totalCount} đánh giá
          </span>
          <div className="reviews-pagination-controls">
            <button
              aria-label="Trang đánh giá trước"
              className="reviews-page-btn"
              disabled={loading || pagination.page <= 1}
              onClick={() => handlePageChange(pagination.page - 1)}
              type="button"
            >
              <ChevronLeft size={15} />
              <span>Trước</span>
            </button>
            {pageNumbers.map((entry) =>
              typeof entry === 'string' ? (
                <span aria-hidden="true" className="reviews-page-ellipsis" key={entry}>
                  …
                </span>
              ) : (
                <button
                  aria-current={entry === pagination.page ? 'page' : undefined}
                  className={`reviews-page-btn is-num ${entry === pagination.page ? 'is-active' : ''}`}
                  disabled={loading}
                  key={entry}
                  onClick={() => handlePageChange(entry)}
                  type="button"
                >
                  {entry}
                </button>
              ),
            )}
            <button
              aria-label="Trang đánh giá tiếp theo"
              className="reviews-page-btn"
              disabled={loading || pagination.page >= pagination.totalPages}
              onClick={() => handlePageChange(pagination.page + 1)}
              type="button"
            >
              <span>Sau</span>
              <ChevronRight size={15} />
            </button>
          </div>
        </nav>
      )}
    </section>
  )
}

export default ProductReviewsSection
