import { apiClient } from '../api/client'

export const REVIEWS_PAGE_SIZE = 10

export function buildReviewSummary(items) {
  const distribution = { 1: 0, 2: 0, 3: 0, 4: 0, 5: 0 }
  let sum = 0
  for (const item of items) {
    const star = Math.min(5, Math.max(1, Math.round(Number(item.rating) || 5)))
    distribution[star] += 1
    sum += star
  }
  return {
    average: items.length > 0 ? Number((sum / items.length).toFixed(1)) : 0,
    count: items.length,
    distribution,
  }
}

function buildReviewApiError(error, defaultMessage) {
  const status = error?.response?.status
  const serverMsg = error?.response?.data?.message || error?.response?.data?.detail
  if (status === 401) {
    return new Error(serverMsg || 'Phiên đăng nhập đã hết hạn hoặc không hợp lệ. Vui lòng đăng nhập lại.')
  }
  if (status === 403) {
    return new Error(serverMsg || 'Bạn không có quyền thực hiện thao tác này hoặc chưa đủ điều kiện đánh giá.')
  }
  if (status === 404) {
    return new Error(serverMsg || 'Không tìm thấy sản phẩm hoặc đánh giá trên máy chủ.')
  }
  if (status === 409) {
    return new Error(serverMsg || 'Bạn đã đánh giá sản phẩm này trước đó.')
  }
  if (status === 400 || status === 422) {
    return new Error(serverMsg || 'Thông tin đánh giá không hợp lệ. Vui lòng kiểm tra lại.')
  }
  if (status >= 500) {
    return new Error(serverMsg || 'Máy chủ đang gặp sự cố. Vui lòng thử lại sau.')
  }
  return new Error(serverMsg || defaultMessage)
}

export async function loadProductReviews(productId, options = {}, signal) {
  const isLegacySignal = options instanceof AbortSignal
  const resolvedOptions = isLegacySignal ? {} : (options ?? {})
  const resolvedSignal = isLegacySignal ? options : signal

  const safePage = Math.max(1, Number(resolvedOptions.page) || 1)
  const safePageSize = Math.min(50, Math.max(1, Number(resolvedOptions.pageSize) || REVIEWS_PAGE_SIZE))
  const params = { page: safePage, pageSize: safePageSize }
  const safeRating = Number(resolvedOptions.rating)
  if (Number.isInteger(safeRating) && safeRating >= 1 && safeRating <= 5) {
    params.rating = safeRating
  }

  try {
    const { data } = await apiClient.get(`/products/${productId}/reviews`, {
      params,
      signal: resolvedSignal,
    })
    if (!Array.isArray(data?.items)) throw new Error('Danh sách đánh giá không hợp lệ.')
    const resolvedPage = Number(data.page) > 0 ? Number(data.page) : safePage
    const resolvedPageSize = Number(data.pageSize) > 0 ? Number(data.pageSize) : safePageSize
    const totalCount = Number.isFinite(Number(data.totalCount)) ? Number(data.totalCount) : data.items.length
    const totalPages = Math.max(
      1,
      Number(data.totalPages) > 0 ? Number(data.totalPages) : Math.ceil(totalCount / resolvedPageSize),
    )
    return {
      source: 'api',
      items: data.items,
      page: resolvedPage,
      pageSize: resolvedPageSize,
      totalCount,
      totalPages,
      summary: data.summary ?? buildReviewSummary(data.items),
      canReview: data.canReview === true,
      myReview: data.myReview ?? null,
    }
  } catch (error) {
    if (error?.name === 'CanceledError' || error?.code === 'ERR_CANCELED' || error?.name === 'AbortError') {
      throw error
    }
    return {
      source: 'api-error',
      items: [],
      page: 1,
      pageSize: safePageSize,
      totalCount: 0,
      totalPages: 1,
      myReview: null,
      canReview: false,
      errorMessage: buildReviewApiError(error, 'Không thể tải đánh giá. Vui lòng thử lại.').message,
    }
  }
}

function reviewBody({ rating, comment }) {
  return { rating: Number(rating), comment: comment.trim() }
}

export async function createProductReview(productId, values) {
  try {
    await apiClient.post(`/products/${productId}/reviews`, reviewBody(values))
  } catch (error) {
    throw buildReviewApiError(error, 'Không thể gửi đánh giá lúc này.')
  }
}

export async function updateProductReview(reviewId, values) {
  try {
    await apiClient.put(`/reviews/${reviewId}`, reviewBody(values))
  } catch (error) {
    throw buildReviewApiError(error, 'Không thể cập nhật đánh giá lúc này.')
  }
}

export async function deleteProductReview(reviewId) {
  try {
    await apiClient.delete(`/reviews/${reviewId}`)
  } catch (error) {
    throw buildReviewApiError(error, 'Không thể xóa đánh giá lúc này.')
  }
}
