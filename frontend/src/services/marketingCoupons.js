import { apiClient } from '../api/client'
import { adminRequestError } from './adminOrders'

export const adminCouponPath = '/admin/coupons'

const couponMessages = {
  COUPON_CODE_TAKEN: 'Mã giảm giá này đã tồn tại.',
  COUPON_USAGE_LIMIT_CONFLICT: 'Giới hạn lượt dùng thấp hơn số lượt đã dùng trên hệ thống.',
  COUPON_IN_USE: 'Không thể xóa mã giảm giá đã được sử dụng trong đơn hàng.',
  COUPON_NOT_FOUND: 'Mã giảm giá này không còn tồn tại. Hãy tải lại danh sách.',
}

export function couponRequestError(error, fallback) {
  const { data, status } = error.response ?? {}
  if (status === 401 || status === 403) return adminRequestError(error)
  return couponMessages[data?.code] || data?.detail || data?.message || fallback
}

export async function saveCoupon(id, values) {
  const response = id === undefined
    ? await apiClient.post(adminCouponPath, values)
    : await apiClient.put(adminCouponPath + '/' + id, values)
  return response.data
}

export function updateCouponStatus(id, isActive) {
  return apiClient.patch(adminCouponPath + '/' + id + '/status', { isActive })
}

export function deleteCoupon(id) {
  return apiClient.delete(adminCouponPath + '/' + id)
}
