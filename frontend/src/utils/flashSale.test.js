import assert from 'node:assert/strict'
import test from 'node:test'
import { validateFlashSaleCampaign } from './flashSale.js'
import { scheduleInstant } from './vietnamDateTime.js'

const futureStart = new Date(Date.now() + 60 * 60 * 1000).toISOString()
const futureEnd = new Date(Date.now() + 2 * 60 * 60 * 1000).toISOString()

test('validateFlashSaleCampaign rejects null, empty, and invalid timestamps', () => {
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale Tết', startsAt: null, endsAt: futureEnd }),
    'Vui lòng chọn thời gian bắt đầu hợp lệ.',
  )
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale Tết', startsAt: futureStart, endsAt: null }),
    'Vui lòng chọn thời gian kết thúc hợp lệ.',
  )
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale Tết', startsAt: '', endsAt: futureEnd }),
    'Vui lòng chọn thời gian bắt đầu hợp lệ.',
  )
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale Tết', startsAt: 'not-a-date', endsAt: futureEnd }),
    'Vui lòng chọn thời gian bắt đầu hợp lệ.',
  )
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale Tết', startsAt: futureEnd, endsAt: futureStart }),
    'Thời gian kết thúc phải sau thời gian bắt đầu.',
  )
})

test('validateFlashSaleCampaign accepts valid UTC instants from scheduleInstant', () => {
  const startsAt = scheduleInstant('2099-01-01T08:00', null)
  const endsAt = scheduleInstant('2099-01-01T20:00', null)
  assert.equal(validateFlashSaleCampaign({ name: 'Sale 2099', startsAt, endsAt }), '')
  assert.equal(
    validateFlashSaleCampaign({ name: 'Sale lỗi', startsAt: scheduleInstant('2027-02-29T15:30', null), endsAt }),
    'Vui lòng chọn thời gian bắt đầu hợp lệ.',
  )
})
