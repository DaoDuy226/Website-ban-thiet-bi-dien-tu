import assert from 'node:assert/strict'
import test from 'node:test'
import {
  collectDescendantCategoryIds,
  resolveAdminImagePreview,
  sameImageReference,
  specsObjectToRows,
  toStoredImagePath,
  validateAndSerializeSpecRows,
  validateImageFiles,
} from './adminCatalogHelpers.js'

const API_BASE = 'https://localhost:7140/api'

test('toStoredImagePath strips local/API origin for /uploads/ paths and keeps external URLs', () => {
  assert.equal(
    toStoredImagePath('https://localhost:7140/uploads/products/a.png', API_BASE),
    '/uploads/products/a.png',
  )
  assert.equal(
    toStoredImagePath('/uploads/variants/b.webp', API_BASE),
    '/uploads/variants/b.webp',
  )
  assert.equal(
    toStoredImagePath('https://store.storeimages.cdn-apple.com/iphone.jpg', API_BASE),
    'https://store.storeimages.cdn-apple.com/iphone.jpg',
  )
  assert.equal(toStoredImagePath('   ', API_BASE), '')
})

test('resolveAdminImagePreview resolves relative /uploads/ paths against API origin', () => {
  assert.equal(
    resolveAdminImagePreview('/uploads/brands/apple.png', API_BASE),
    'https://localhost:7140/uploads/brands/apple.png',
  )
  assert.equal(
    resolveAdminImagePreview('https://cdn.example.com/item.jpg', API_BASE),
    'https://cdn.example.com/item.jpg',
  )
})

test('sameImageReference matches relative path and API-origin absolute URL', () => {
  assert.equal(
    sameImageReference('https://localhost:7140/uploads/products/a.jpg', '/uploads/products/a.jpg', API_BASE),
    true,
  )
  assert.equal(
    sameImageReference('/uploads/products/a.jpg', '/uploads/products/b.jpg', API_BASE),
    false,
  )
  assert.equal(sameImageReference('', '/uploads/products/a.jpg', API_BASE), false)
})

test('specsObjectToRows and validateAndSerializeSpecRows preserve JSON arrays, numbers, and booleans', () => {
  const original = {
    'Màn hình': '6.1 inch OLED',
    connectivity: ['5G', 'Wi-Fi 7'],
    warrantyMonths: 12,
    supportsNfc: true,
  }
  const rows = specsObjectToRows(original)
  const serialized = validateAndSerializeSpecRows(rows)
  assert.equal(serialized.ok, true)
  assert.deepEqual(serialized.specifications, original)
})

test('validateAndSerializeSpecRows rejects duplicates, incomplete rows, and invalid JSON', () => {
  const dup = validateAndSerializeSpecRows([
    { key: 'RAM', value: '8 GB', valueType: 'string' },
    { key: 'ram', value: '16 GB', valueType: 'string' },
  ])
  assert.equal(dup.ok, false)
  assert.match(dup.error, /trùng lặp/i)

  const missingVal = validateAndSerializeSpecRows([
    { key: 'Pin', value: '  ', valueType: 'string' },
  ])
  assert.equal(missingVal.ok, false)

  const missingKey = validateAndSerializeSpecRows([
    { key: '', value: '5000 mAh', valueType: 'string' },
  ])
  assert.equal(missingKey.ok, false)

  const badJson = validateAndSerializeSpecRows([
    { key: 'connectivity', value: '["5G", broken', valueType: 'json' },
  ])
  assert.equal(badJson.ok, false)
  assert.match(badJson.error, /JSON/i)

  const empty = validateAndSerializeSpecRows([{ key: '', value: '', valueType: 'string' }])
  assert.deepEqual(empty, { ok: true, specifications: null })
})

test('collectDescendantCategoryIds includes self, descendants, and handles cycles safely', () => {
  const categories = [
    { id: 1, parentId: null },
    { id: 2, parentId: 1 },
    { id: 3, parentId: 2 },
    { id: 4, parentId: 3 },
    { id: 5, parentId: null },
  ]
  const descendants = collectDescendantCategoryIds(categories, 1)
  assert.deepEqual([...descendants].sort(), [1, 2, 3, 4])

  const cyclic = [
    { id: 10, parentId: 11 },
    { id: 11, parentId: 10 },
  ]
  assert.deepEqual([...collectDescendantCategoryIds(cyclic, 10)].sort(), [10, 11])
})

test('validateImageFiles checks count, mime type, empty file, and size limit', () => {
  assert.equal(validateImageFiles([{ name: 'a.jpg', type: 'image/jpeg', size: 1000 }]).ok, true)
  assert.equal(validateImageFiles([]).ok, false)
  assert.equal(validateImageFiles([{ name: 'a.svg', type: 'image/svg+xml', size: 1000 }]).ok, false)
  assert.equal(validateImageFiles([{ name: 'a.png', type: 'image/png', size: 0 }]).ok, false)
  assert.equal(
    validateImageFiles([{ name: 'big.webp', type: 'image/webp', size: 6 * 1024 * 1024 }]).ok,
    false,
  )
  const eleven = Array.from({ length: 11 }, (_, i) => ({ name: `${i}.jpg`, type: 'image/jpeg', size: 10 }))
  assert.equal(validateImageFiles(eleven).ok, false)
})
