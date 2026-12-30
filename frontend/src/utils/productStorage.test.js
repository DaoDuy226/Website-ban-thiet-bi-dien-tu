import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { MAX_COMPARE_ITEMS, normalizeCompareItems } from './productStorage.js'

describe('normalizeCompareItems', () => {
  it('keeps URL-seeded items without a name until API hydration fills them', () => {
    assert.deepEqual(
      normalizeCompareItems([
        { id: 12, name: '', slug: '' },
        { id: 18 },
        { id: 25, name: '  iPhone 16 Pro  ', slug: 'iphone-16-pro' },
      ]),
      [
        { id: 12, name: '', slug: '' },
        { id: 18, name: '', slug: '' },
        { id: 25, name: 'iPhone 16 Pro', slug: 'iphone-16-pro' },
      ],
    )
  })

  it('rejects invalid ids, deduplicates ids, and caps at MAX_COMPARE_ITEMS', () => {
    assert.deepEqual(
      normalizeCompareItems([
        { id: 0, name: 'Zero' },
        { id: -5, name: 'Negative' },
        { id: 'abc', name: 'NaN' },
        { id: 1, name: 'One', slug: 'one' },
        { id: 1, name: 'Duplicate One', slug: 'dup' },
        { id: 2, name: '' },
        { id: 3, name: '' },
        { id: 4, name: '' },
        { id: 5, name: 'Overflow' },
      ]),
      [
        { id: 1, name: 'One', slug: 'one' },
        { id: 2, name: '', slug: '' },
        { id: 3, name: '', slug: '' },
        { id: 4, name: '', slug: '' },
      ],
    )
    assert.equal(MAX_COMPARE_ITEMS, 4)
  })
})
