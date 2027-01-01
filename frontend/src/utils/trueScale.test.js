import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import {
  clampPxPerMm,
  computeTilt,
  computeTrueScaleLayout,
  DEFAULT_PX_PER_MM,
  formatDimensionsSummary,
  formatWeightSummary,
  MAX_PX_PER_MM,
  MIN_PX_PER_MM,
  normalizeDeviceDimensions,
  PX_PER_MM_STORAGE_KEY,
  readStoredPxPerMm,
  sanitizeColorHex,
  sortViewerImages,
  writeStoredPxPerMm,
} from './trueScale.js'

function createMemoryStorage() {
  const map = new Map()
  return {
    getItem(key) {
      return map.has(key) ? map.get(key) : null
    },
    setItem(key, value) {
      map.set(key, String(value))
    },
    removeItem(key) {
      map.delete(key)
    },
  }
}

describe('trueScale calibration storage', () => {
  it('reads default scale when storage is empty or invalid and persists calibrated values under mach_px_per_mm', () => {
    const storage = createMemoryStorage()
    assert.deepEqual(readStoredPxPerMm(storage), { scale: DEFAULT_PX_PER_MM, calibrated: false })

    const saved = writeStoredPxPerMm(4.25, storage)
    assert.equal(saved.scale, 4.25)
    assert.equal(saved.calibrated, true)
    assert.equal(storage.getItem(PX_PER_MM_STORAGE_KEY), '4.25')
    assert.deepEqual(readStoredPxPerMm(storage), { scale: 4.25, calibrated: true })

    const reset = writeStoredPxPerMm(DEFAULT_PX_PER_MM, storage)
    assert.equal(reset.calibrated, false)
    assert.equal(storage.getItem(PX_PER_MM_STORAGE_KEY), null)
  })

  it('clamps out-of-range calibration values safely', () => {
    assert.equal(clampPxPerMm(0.2), MIN_PX_PER_MM)
    assert.equal(clampPxPerMm(99), MAX_PX_PER_MM)
    assert.equal(clampPxPerMm('invalid'), DEFAULT_PX_PER_MM)
  })
})

describe('computeTrueScaleLayout', () => {
  const sampleDevices = [
    { id: 1, name: 'iPhone 16', dimensions: { widthMm: 71.6, heightMm: 147.6, thicknessMm: 7.8, weightG: 170, screenInch: 6.1, formFactor: 'phone' } },
    { id: 2, name: 'Galaxy S25 Ultra', dimensions: { widthMm: 77.6, heightMm: 162.8, thicknessMm: 8.2, weightG: 218, screenInch: 6.9, formFactor: 'phone' } },
    { id: 3, name: 'No Dimensions', dimensions: null },
    { id: 4, name: 'iPad Air', dimensions: { widthMm: 178.5, heightMm: 247.6, thicknessMm: 6.1, weightG: 460, formFactor: 'tablet' } },
    { id: 5, name: 'Fifth Overflow Device', dimensions: { widthMm: 60, heightMm: 120 } },
  ]

  it('handles 1-4 devices, separates unmeasured fallback items, and positions side-by-side with thickness bars', () => {
    const layout = computeTrueScaleLayout({ devices: sampleDevices, mode: 'side', referenceId: 'card' })
    assert.equal(layout.chosenCount, 4)
    assert.equal(layout.measured.length, 3)
    assert.deepEqual(layout.unmeasured, [{ id: 3, name: 'No Dimensions' }])
    assert.ok(layout.measured[0].sideX > layout.measured[0].frontX + layout.measured[0].widthMm)
    assert.equal(layout.measured[0].frontY + layout.measured[0].heightMm, layout.baselineY)
    assert.equal(layout.measured[1].frontY + layout.measured[1].heightMm, layout.baselineY)
    assert.equal(layout.reference?.id, 'card')
    assert.equal(layout.reference?.widthMm, 85.6)
    assert.equal(layout.reference?.heightMm, 53.98)
  })

  it('centers overlapping devices in overlay mode and supports A4 reference', () => {
    const layout = computeTrueScaleLayout({
      devices: sampleDevices.slice(0, 2),
      mode: 'overlay',
      referenceId: 'a4',
    })
    assert.equal(layout.mode, 'overlay')
    assert.equal(layout.measured[0].sideX, null)
    const center0 = layout.measured[0].frontX + layout.measured[0].widthMm / 2
    const center1 = layout.measured[1].frontX + layout.measured[1].widthMm / 2
    assert.ok(Math.abs(center0 - center1) < 0.001)
    assert.equal(layout.reference?.widthMm, 210)
    assert.equal(layout.reference?.heightMm, 297)
  })

  it('returns null for missing or non-positive dimensions and formats summaries cleanly', () => {
    assert.equal(normalizeDeviceDimensions(null), null)
    assert.equal(normalizeDeviceDimensions({ widthMm: 0, heightMm: 100 }), null)
    assert.equal(
      formatDimensionsSummary({ widthMm: 71.6, heightMm: 147.6, thicknessMm: 7.8 }),
      '147.6 × 71.6 × 7.8 mm',
    )
    assert.equal(formatWeightSummary(170), '170 g')
    assert.equal(formatWeightSummary(1650), '1.65 kg (1650 g)')
  })
})

describe('Product3DViewer pure helpers', () => {
  it('sorts images by sortOrder and filters invalid entries', () => {
    const sorted = sortViewerImages([
      { id: 3, url: '/img3.jpg', sortOrder: 2 },
      { id: 1, url: '/img1.jpg', sortOrder: 0 },
      { id: 4, url: '' },
      { id: 2, url: '/img2.jpg', sortOrder: 1 },
    ])
    assert.deepEqual(sorted.map((item) => item.id), [1, 2, 3])
    assert.deepEqual(sortViewerImages(null), [])
  })

  it('validates colorHex and disables tilt under prefers-reduced-motion', () => {
    assert.equal(sanitizeColorHex('#2563eb'), '#2563eb')
    assert.equal(sanitizeColorHex('#abc'), '#aabbcc')
    assert.equal(sanitizeColorHex('red'), undefined)

    const rect = { left: 0, top: 0, width: 200, height: 200 }
    const active = computeTilt({ clientX: 200, clientY: 0, rect, maxDeg: 10, reducedMotion: false })
    assert.equal(active.rotateY, 10)
    assert.equal(active.rotateX, 10)

    const reduced = computeTilt({ clientX: 200, clientY: 0, rect, maxDeg: 10, reducedMotion: true })
    assert.deepEqual(reduced, { rotateX: 0, rotateY: 0, glareX: 50, glareY: 50 })
  })
})
