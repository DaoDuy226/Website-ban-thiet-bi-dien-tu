import { apiClient, getAccessToken } from '../api/client'

const REVIEWS_STORAGE_KEY = 'mach_product_reviews_v1'

const SEED_REVIEWS_BY_CATEGORY = {
  'dien-thoai': [
    {
      id: 'seed-p1',
      rating: 5,
      userName: 'Nguyễn Minh Quân',
      comment: 'Màn hình rất sáng, vuốt chạm 120Hz mượt, pin dùng cả ngày làm việc thoải mái. Giao hàng nhanh đúng hẹn.',
      createdAt: '2026-12-12T08:15:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
    {
      id: 'seed-p2',
      rating: 4,
      userName: 'Trần Thảo Vy',
      comment: 'Camera chụp đêm rõ nét, khung máy cầm chắc tay. Hộp còn nguyên seal, đầy đủ hóa đơn.',
      createdAt: '2026-12-09T14:30:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
    {
      id: 'seed-p3',
      rating: 5,
      userName: 'Lê Hoàng Nam',
      comment: 'Đổi từ đời cũ lên thấy tốc độ mở ứng dụng và tản nhiệt cải thiện rõ rệt. Rất đáng nâng cấp.',
      createdAt: '2026-12-05T09:45:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
  ],
  laptop: [
    {
      id: 'seed-l1',
      rating: 5,
      userName: 'Phạm Đức Anh',
      comment: 'Build kim loại cứng cáp, chạy Docker và biên dịch dự án rất nhanh, quạt chạy êm.',
      createdAt: '2026-12-11T10:20:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
    {
      id: 'seed-l2',
      rating: 4,
      userName: 'Võ Thị Lan Anh',
      comment: 'Màn hình chuẩn màu, bàn phím gõ thích tay, pin dùng văn phòng được hơn 10 tiếng.',
      createdAt: '2026-12-07T16:05:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
  ],
  default: [
    {
      id: 'seed-d1',
      rating: 5,
      userName: 'Đặng Gia Bảo',
      comment: 'Sản phẩm chính hãng, đóng gói cẩn thận, thông số đúng mô tả và hoạt động ổn định.',
      createdAt: '2026-12-10T11:00:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
    {
      id: 'seed-d2',
      rating: 4,
      userName: 'Nguyễn Khánh Linh',
      comment: 'Thiết kế gọn đẹp, dễ kết nối và trải nghiệm mượt mà ngay khi mở hộp.',
      createdAt: '2026-12-06T07:40:00Z',
      verified: false,
      isDemo: true,
      isMine: false,
    },
  ],
}

function readStoredMap() {
  try {
    const raw = localStorage.getItem(REVIEWS_STORAGE_KEY)
    const parsed = raw ? JSON.parse(raw) : {}
    return parsed && typeof parsed === 'object' ? parsed : {}
  } catch {
    return {}
  }
}

function writeStoredMap(map) {
  try {
    localStorage.setItem(REVIEWS_STORAGE_KEY, JSON.stringify(map))
  } catch {
    // Bỏ qua nếu trình duyệt chặn storage
  }
}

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

function getLocalReviewsForProduct(product) {
  const stored = readStoredMap()[String(product.id)]
  const seeds = (SEED_REVIEWS_BY_CATEGORY[product.categorySlug] || SEED_REVIEWS_BY_CATEGORY.default)
    .map((item) => ({
      ...item,
      id: `${product.id}-${item.id}`,
      productId: product.id,
      verified: false,
      isDemo: true,
    }))
  const userEntries = Array.isArray(stored)
    ? stored.map((item) => ({ ...item, verified: false, isDemo: true }))
    : []
  return [...userEntries, ...seeds]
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

export async function loadProductReviews(product) {
  try {
    const { data } = await apiClient.get(`/products/${product.id}/reviews`, {
      params: { page: 1, pageSize: 50 },
    })
    if (data && Array.isArray(data.items)) {
      return {
        source: 'api',
        items: data.items,
        summary: data.summary || buildReviewSummary(data.items),
        canReview: typeof data.canReview === 'boolean' ? data.canReview : Boolean(getAccessToken()),
        canReviewReason: data.canReviewReason || '',
      }
    }
    const invalidError = new Error('Phản hồi đánh giá từ máy chủ không hợp lệ.')
    invalidError.response = { status: 500 }
    throw invalidError
  } catch (error) {
    // Chỉ fallback dữ liệu cục bộ khi API thực sự không kết nối được và người dùng chưa đăng nhập
    if (!error?.response && !getAccessToken()) {
      const items = getLocalReviewsForProduct(product)
      return {
        source: 'local',
        items,
        summary: buildReviewSummary(items),
        canReview: true,
        canReviewReason: '',
      }
    }

    const apiError = buildReviewApiError(error, 'Không thể tải danh sách đánh giá từ máy chủ.')
    return {
      source: 'api-error',
      status: error?.response?.status ?? 0,
      errorMessage: apiError.message,
      items: [],
      summary: buildReviewSummary([]),
      canReview: false,
      canReviewReason: '',
    }
  }
}

export async function createProductReview(product, payload) {
  const cleanPayload = {
    rating: Number(payload.rating),
    comment: String(payload.comment || '').trim(),
  }

  try {
    const { data } = await apiClient.post(`/products/${product.id}/reviews`, cleanPayload)
    return { source: 'api', review: { ...data, isMine: true } }
  } catch (error) {
    // Không che giấu lỗi HTTP (401/403/404/409/5xx) hoặc lỗi khi đã đăng nhập
    if (error?.response || getAccessToken()) {
      throw buildReviewApiError(error, 'Không thể gửi đánh giá lúc này.')
    }
  }

  const map = readStoredMap()
  const key = String(product.id)
  const existing = Array.isArray(map[key]) ? map[key] : []
  const created = {
    id: `local-${Date.now()}`,
    productId: product.id,
    rating: cleanPayload.rating,
    comment: cleanPayload.comment,
    userName: String(payload.userName || '').trim() || 'Khách hàng Se347',
    createdAt: new Date().toISOString(),
    updatedAt: null,
    verified: false,
    isDemo: true,
    isMine: true,
  }
  map[key] = [created, ...existing]
  writeStoredMap(map)
  return { source: 'local', review: created }
}

export async function updateProductReview(productId, reviewId, payload) {
  const cleanPayload = {
    rating: Number(payload.rating),
    comment: String(payload.comment || '').trim(),
  }

  if (String(reviewId).startsWith('local-')) {
    if (getAccessToken()) {
      throw new Error('Không thể cập nhật đánh giá cục bộ bằng tài khoản máy chủ.')
    }
    const map = readStoredMap()
    const key = String(productId)
    const existing = Array.isArray(map[key]) ? map[key] : []
    let updatedItem = null
    map[key] = existing.map((item) => {
      if (item.id !== reviewId) return item
      updatedItem = {
        ...item,
        rating: cleanPayload.rating,
        comment: cleanPayload.comment,
        updatedAt: new Date().toISOString(),
      }
      return updatedItem
    })
    if (!updatedItem) {
      throw new Error('Không tìm thấy đánh giá cục bộ để cập nhật.')
    }
    writeStoredMap(map)
    return { source: 'local', review: updatedItem }
  }

  if (!getAccessToken()) {
    throw new Error('Vui lòng đăng nhập để chỉnh sửa đánh giá này.')
  }

  try {
    const { data } = await apiClient.put(`/reviews/${reviewId}`, cleanPayload)
    return { source: 'api', review: { ...data, isMine: true } }
  } catch (error) {
    throw buildReviewApiError(error, 'Không thể cập nhật đánh giá lúc này.')
  }
}

export async function deleteProductReview(productId, reviewId) {
  if (String(reviewId).startsWith('local-')) {
    if (getAccessToken()) {
      throw new Error('Không thể xóa đánh giá cục bộ bằng tài khoản máy chủ.')
    }
    const map = readStoredMap()
    const key = String(productId)
    const existing = Array.isArray(map[key]) ? map[key] : []
    const next = existing.filter((item) => item.id !== reviewId)
    if (next.length === existing.length) {
      throw new Error('Không tìm thấy đánh giá cục bộ để xóa.')
    }
    map[key] = next
    writeStoredMap(map)
    return { source: 'local' }
  }

  if (!getAccessToken()) {
    throw new Error('Vui lòng đăng nhập để xóa đánh giá này.')
  }

  try {
    await apiClient.delete(`/reviews/${reviewId}`)
    return { source: 'api' }
  } catch (error) {
    throw buildReviewApiError(error, 'Không thể xóa đánh giá lúc này.')
  }
}
