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
      verified: true,
      isMine: false,
    },
    {
      id: 'seed-p2',
      rating: 4,
      userName: 'Trần Thảo Vy',
      comment: 'Camera chụp đêm rõ nét, khung máy cầm chắc tay. Hộp còn nguyên seal, đầy đủ hóa đơn.',
      createdAt: '2026-12-09T14:30:00Z',
      verified: true,
      isMine: false,
    },
    {
      id: 'seed-p3',
      rating: 5,
      userName: 'Lê Hoàng Nam',
      comment: 'Đổi từ đời cũ lên thấy tốc độ mở ứng dụng và tản nhiệt cải thiện rõ rệt. Rất đáng nâng cấp.',
      createdAt: '2026-12-05T09:45:00Z',
      verified: true,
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
      verified: true,
      isMine: false,
    },
    {
      id: 'seed-l2',
      rating: 4,
      userName: 'Võ Thị Lan Anh',
      comment: 'Màn hình chuẩn màu, bàn phím gõ thích tay, pin dùng văn phòng được hơn 10 tiếng.',
      createdAt: '2026-12-07T16:05:00Z',
      verified: true,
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
      verified: true,
      isMine: false,
    },
    {
      id: 'seed-d2',
      rating: 4,
      userName: 'Nguyễn Khánh Linh',
      comment: 'Thiết kế gọn đẹp, dễ kết nối và trải nghiệm mượt mà ngay khi mở hộp.',
      createdAt: '2026-12-06T07:40:00Z',
      verified: true,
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
    .map((item) => ({ ...item, id: `${product.id}-${item.id}`, productId: product.id }))
  const userEntries = Array.isArray(stored) ? stored : []
  return [...userEntries, ...seeds]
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
        canReview: data.canReview ?? Boolean(getAccessToken()),
      }
    }
  } catch {
    // Dự phòng dữ liệu local khi BE chưa mở endpoint đánh giá
  }

  const items = getLocalReviewsForProduct(product)
  return {
    source: 'local',
    items,
    summary: buildReviewSummary(items),
    canReview: true,
  }
}

export async function createProductReview(product, payload) {
  const cleanPayload = {
    rating: Number(payload.rating),
    comment: String(payload.comment || '').trim(),
  }

  if (getAccessToken()) {
    try {
      const { data } = await apiClient.post(`/products/${product.id}/reviews`, cleanPayload)
      return { source: 'api', review: { ...data, isMine: true } }
    } catch (error) {
      const status = error.response?.status
      if (status === 400 || status === 403 || status === 409) {
        const msg =
          error.response?.data?.message ||
          error.response?.data?.detail ||
          'Không thể gửi đánh giá lúc này.'
        throw new Error(msg)
      }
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
    verified: true,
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

  if (getAccessToken() && !String(reviewId).startsWith('local-')) {
    try {
      const { data } = await apiClient.put(`/reviews/${reviewId}`, cleanPayload)
      return { source: 'api', review: { ...data, isMine: true } }
    } catch (error) {
      if (error.response?.status && error.response.status < 500 && error.response.status !== 404) {
        throw new Error(error.response?.data?.message || 'Không thể cập nhật đánh giá.')
      }
    }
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
  writeStoredMap(map)
  return { source: 'local', review: updatedItem }
}

export async function deleteProductReview(productId, reviewId) {
  if (getAccessToken() && !String(reviewId).startsWith('local-')) {
    try {
      await apiClient.delete(`/reviews/${reviewId}`)
      return { source: 'api' }
    } catch (error) {
      if (error.response?.status && error.response.status < 500 && error.response.status !== 404) {
        throw new Error(error.response?.data?.message || 'Không thể xóa đánh giá.')
      }
    }
  }

  const map = readStoredMap()
  const key = String(productId)
  const existing = Array.isArray(map[key]) ? map[key] : []
  map[key] = existing.filter((item) => item.id !== reviewId)
  writeStoredMap(map)
  return { source: 'local' }
}
