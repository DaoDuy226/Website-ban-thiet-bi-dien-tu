import { apiClient } from '../api/client'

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
  return new Error(serverMsg || defaultMessage)
}

export async function loadProductReviews(productId, signal) {
  try {
    const { data } = await apiClient.get(`/products/${productId}/reviews`, {
      params: { page: 1, pageSize: 50 },
      signal,
    })
    if (data && Array.isArray(data.items)) {
      return {
        source: 'api',
        items: data.items,
        myReview: data.myReview || null,
        summary: data.summary || buildReviewSummary(data.items),
        canReview: Boolean(data.canReview),
        errorMessage: '',
      }
    }
    const invalidError = new Error('Phản hồi đánh giá từ máy chủ không hợp lệ.')
    invalidError.response = { status: 500 }
    throw invalidError
  } catch (error) {
    return {
      source: 'api-error',
      status: error?.response?.status ?? 0,
      items: [],
      myReview: null,
      canReview: false,
      errorMessage: buildReviewApiError(error, 'Không thể tải đánh giá. Vui lòng thử lại.').message,
    }
  }
}

function reviewBody({ rating, comment }) {
  return { rating: Number(rating), comment: String(comment || '').trim() }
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
