import assert from 'node:assert/strict'
import test from 'node:test'
import {
  readReconciliationFilters,
  reconciliationApiQuery,
  reconciliationCaseEndpoint,
  reconciliationErrorMessage,
  reconciliationResolutionPayload,
  reconciliationSearch,
} from './adminReconciliation.js'

test('list filters default to pending and constrain type, status and pagination', () => {
  assert.deepEqual(readReconciliationFilters(new URLSearchParams('kind=bad&status=bad&page=2147483647')), {
    kind: 'duplicate', status: 'pendingReview', page: 1,
  })
  assert.deepEqual(readReconciliationFilters(new URLSearchParams('kind=cancelled&status=all&page=3')), {
    kind: 'cancelled', status: 'all', page: 3,
  })
  assert.equal(readReconciliationFilters(new URLSearchParams('page=12abc')).page, 1)
  assert.equal(reconciliationApiQuery({ page: 3, status: 'resolved' }), 'page=3&pageSize=20&status=resolved')
  assert.equal(reconciliationApiQuery({ page: 1, status: 'all' }), 'page=1&pageSize=20')
  assert.equal(reconciliationSearch({ kind: 'cancelled', status: 'resolved', page: 2 }), '?kind=cancelled&status=resolved&page=2')
})

test('detail and resolve use the correct PR #134 endpoint for both case types', () => {
  assert.equal(reconciliationCaseEndpoint('duplicate', '6'), '/admin/payment-reconciliations/6')
  assert.equal(reconciliationCaseEndpoint('cancelled', '6'), '/admin/cancelled-payment-reconciliations/6')
  assert.equal(reconciliationCaseEndpoint('other', '6'), null)
  assert.equal(reconciliationCaseEndpoint('duplicate', '2147483648'), null)
  assert.equal(reconciliationCaseEndpoint('duplicate', '7/resolve'), null)
})

test('resolution requires a trimmed note within the API length limit', () => {
  assert.deepEqual(reconciliationResolutionPayload('   Đã liên hệ khách.  '), { resolutionNote: 'Đã liên hệ khách.' })
  assert.equal(reconciliationResolutionPayload('  '), null)
  assert.equal(reconciliationResolutionPayload('a'.repeat(2000))?.resolutionNote.length, 2000)
  assert.equal(reconciliationResolutionPayload('a'.repeat(2001)), null)
})

test('permission, missing API and concurrent resolution display distinct messages', () => {
  const error = (status, data) => ({ response: { status, data } })
  assert.match(reconciliationErrorMessage(error(401), 'detail'), /đăng nhập lại/)
  assert.match(reconciliationErrorMessage(error(403), 'detail'), /quản trị viên/)
  assert.match(reconciliationErrorMessage(error(404), 'list'), /API đối soát chưa có/)
  assert.match(reconciliationErrorMessage(error(404), 'detail'), /Không tìm thấy hồ sơ/)
  assert.match(reconciliationErrorMessage(error(409, { code: 'RECONCILIATION_ALREADY_RESOLVED' }), 'resolve'), /phiên khác/)
})
