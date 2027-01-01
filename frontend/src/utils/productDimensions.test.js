import assert from 'node:assert/strict'
import test from 'node:test'
import {
  buildDimensionRows,
  dimensionsToForm,
  normalizeTrueScaleFields,
  parseProductDimensions,
  validateAndSerializeDimensions,
} from './productDimensions.js'

const PHONE = {
  widthMm: 71.6,
  heightMm: 147.6,
  thicknessMm: 7.8,
  weightG: 170,
  screenInch: 6.1,
  formFactor: 'phone',
}

test('parseProductDimensions keeps valid API data and returns null when a side is missing or invalid', () => {
  assert.deepEqual(parseProductDimensions(PHONE), PHONE)
  assert.equal(parseProductDimensions(null), null)
  assert.equal(parseProductDimensions(undefined), null)
  assert.equal(parseProductDimensions({}), null)
  assert.equal(parseProductDimensions({ ...PHONE, thicknessMm: null }), null)
  assert.equal(parseProductDimensions({ ...PHONE, widthMm: 0 }), null)
  assert.equal(parseProductDimensions({ ...PHONE, heightMm: 1000.1 }), null)
})

test('parseProductDimensions ignores bad optional values', () => {
  assert.deepEqual(parseProductDimensions({ ...PHONE, weightG: -1, screenInch: 'x', formFactor: 'car' }), {
    ...PHONE,
    weightG: null,
    screenInch: null,
    formFactor: null,
  })
})

test('normalizeTrueScaleFields is safe for products without measurements or colors', () => {
  const result = normalizeTrueScaleFields({
    id: 27,
    dimensions: null,
    variants: [{ id: 1, colorHex: '#1F2020' }, { id: 2, colorHex: null }, { id: 3, colorHex: 'red' }],
  })
  assert.equal(result.dimensions, null)
  assert.deepEqual(result.variants.map((variant) => variant.colorHex), ['#1F2020', null, null])
  assert.equal(normalizeTrueScaleFields(null), null)
  assert.deepEqual(buildDimensionRows(result), [])
})

test('buildDimensionRows shows size and weight', () => {
  assert.deepEqual(
    buildDimensionRows({ dimensions: PHONE }).map((row) => row.value),
    ['147.6 × 71.6 × 7.8 mm', '170 g'],
  )
  assert.equal(buildDimensionRows({ dimensions: { ...PHONE, weightG: null } }).length, 1)
})

test('admin form round-trips measurements and clears them when every number is empty', () => {
  assert.deepEqual(validateAndSerializeDimensions(dimensionsToForm(PHONE)), { ok: true, dimensions: PHONE })
  assert.deepEqual(dimensionsToForm(null), {})
  assert.deepEqual(validateAndSerializeDimensions({}), { ok: true, dimensions: null })
  assert.deepEqual(validateAndSerializeDimensions({ widthMm: ' ', formFactor: 'phone' }), {
    ok: true,
    dimensions: null,
  })
})

test('admin form rejects incomplete or out-of-range measurements', () => {
  const sides = { widthMm: '71.6', heightMm: '147.6', thicknessMm: '7.8' }
  assert.equal(validateAndSerializeDimensions(sides).ok, true)
  assert.equal(validateAndSerializeDimensions({ ...sides, widthMm: '1000' }).ok, true)
  assert.equal(validateAndSerializeDimensions({ ...sides, thicknessMm: '' }).ok, false)
  assert.equal(validateAndSerializeDimensions({ weightG: '170' }).ok, false)
  for (const bad of ['0', '-1', '1000.1', 'abc']) {
    assert.match(validateAndSerializeDimensions({ ...sides, widthMm: bad }).error, /tối đa 1000 mm/)
  }
  assert.equal(validateAndSerializeDimensions({ ...sides, weightG: '0' }).ok, false)
})
