export const reconciliationPath = '/admin/reconciliations'
export const reconciliationPageSize = 20
const maxPage = Math.floor(2147483647 / reconciliationPageSize) + 1

export const reconciliationKinds = {
  duplicate: { label: 'Thanh toán trùng', endpoint: '/admin/payment-reconciliations' },
  cancelled: { label: 'Thanh toán cho đơn đã hủy', endpoint: '/admin/cancelled-payment-reconciliations' },
}

export const reconciliationStatuses = {
  pendingReview: { label: 'Chờ xử lý', tone: 'amber' },
  resolved: { label: 'Đã xử lý', tone: 'green' },
}

export const reconciliationPaymentStatuses = {
  pending: { label: 'Đang chờ', tone: 'amber' },
  succeeded: { label: 'Thành công', tone: 'green' },
  failed: { label: 'Thất bại', tone: 'gray' },
  cancelled: { label: 'Đã hủy', tone: 'gray' },
  expired: { label: 'Hết hạn', tone: 'gray' },
}

export function validReconciliationId(value) {
  return /^[1-9]\d*$/.test(String(value)) && Number(value) <= 2147483647
}

export function readReconciliationFilters(params) {
  const selectedKind = params.get('kind')
  const selectedStatus = params.get('status')
  const selectedPage = params.get('page')
  const page = /^[1-9]\d*$/.test(selectedPage ?? '') && Number(selectedPage) <= maxPage
    ? Number(selectedPage)
    : 1
  return {
    kind: Object.hasOwn(reconciliationKinds, selectedKind) ? selectedKind : 'duplicate',
    status: selectedStatus === 'resolved' || selectedStatus === 'all' ? selectedStatus : 'pendingReview',
    page,
  }
}

export function reconciliationSearch({ kind, status, page }) {
  const params = new URLSearchParams({ kind, status })
  if (page > 1) params.set('page', String(page))
  return '?' + params.toString()
}

export function reconciliationApiQuery({ page, status }) {
  const params = new URLSearchParams({ page: String(page), pageSize: String(reconciliationPageSize) })
  if (status !== 'all') params.set('status', status)
  return params.toString()
}

export function reconciliationCaseEndpoint(kind, caseId) {
  if (!Object.hasOwn(reconciliationKinds, kind) || !validReconciliationId(caseId)) return null
  return reconciliationKinds[kind].endpoint + '/' + caseId
}

export const resolutionNoteLimit = 2000

export function reconciliationResolutionPayload(note) {
  const resolutionNote = note.trim()
  return resolutionNote.length > 0 && resolutionNote.length <= resolutionNoteLimit ? { resolutionNote } : null
}

export function reconciliationErrorMessage(error, action) {
  const { status, data } = error.response ?? {}
  if (status === 401) return 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.'
  if (status === 403) return 'Chỉ quản trị viên mới có quyền truy cập hồ sơ đối soát.'
  if (status === 404) return action === 'list'
    ? 'API đối soát chưa có trên máy chủ này. Hãy kiểm tra phiên bản backend.'
    : 'Không tìm thấy hồ sơ đối soát.'
  if (status === 409 && data?.code === 'RECONCILIATION_ALREADY_RESOLVED') {
    return 'Hồ sơ đã được xử lý ở phiên khác. Đang tải lại thông tin mới nhất.'
  }
  if (status === 400 && data?.errors?.resolutionNote) return 'Nhập ghi chú xử lý từ 1 đến 2000 ký tự.'
  if (status === 400) return 'Máy chủ từ chối dữ liệu đã gửi. Hãy kiểm tra lại.'
  if (action === 'resolve') return 'Chưa xác nhận được kết quả xử lý. Hãy tải lại hồ sơ trước khi thử lại.'
  return 'Không thể tải dữ liệu đối soát. Vui lòng thử lại.'
}
