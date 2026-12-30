import assert from 'node:assert/strict'
import test from 'node:test'
import { fromVietnamMinute, scheduleInstant, toVietnamMinute } from './vietnamDateTime.js'

test('admin schedules use Vietnam time across midnight and round trip to UTC', () => {
  assert.equal(toVietnamMinute('2026-12-31T18:30:28Z'), '2027-01-01T01:30')
  assert.equal(toVietnamMinute('2026-12-31T17:00:00Z'), '2027-01-01T00:00')
  assert.equal(fromVietnamMinute('2027-01-01T01:30'), '2026-12-31T18:30:00.000Z')
  assert.equal(fromVietnamMinute('2027-01-01T00:00'), '2026-12-31T17:00:00.000Z')
  assert.equal(fromVietnamMinute('2027-02-29T15:30'), null)
  assert.equal(fromVietnamMinute('2027-01-01T24:00'), null)
  assert.equal(toVietnamMinute('invalid'), '')
})

test('editing without changing the displayed minute preserves the full stored timestamp', () => {
  const saved = '2026-12-31T18:30:28.456Z'
  assert.equal(scheduleInstant('2027-01-01T01:30', saved), saved)
  assert.equal(scheduleInstant('2027-01-01T01:31', saved), '2026-12-31T18:31:00.000Z')
  assert.equal(scheduleInstant('', saved), null)
})
