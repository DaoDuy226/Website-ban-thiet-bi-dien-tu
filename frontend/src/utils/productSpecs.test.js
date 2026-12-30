import assert from 'node:assert/strict'
import test from 'node:test'
import {
  extractProductHighlights,
  extractQuickSpecs,
  getCanonicalSpecs,
  parseComparableBattery,
  parseMaxCapacityToGb,
  readConnectivityList,
  resolveColorSwatchHex,
} from './productSpecs.js'

test('getCanonicalSpecs maps Vietnamese seeded phone specs and avoids duplicating extras', () => {
  const specs = {
    'Màn hình': '6.1 inch Super Retina XDR OLED (2556 x 1179), 60Hz',
    'Bộ xử lý': 'Apple A18 (3 nm, 6 nhân CPU, 5 nhân GPU)',
    RAM: '8 GB',
    'Bộ nhớ trong': '128 GB / 256 GB',
    Camera: 'Sau 48 MP + 12 MP Ultra Wide; Trước 12 MP',
    Pin: 'Xem video lên đến 22 giờ (trực tuyến 18 giờ), sạc nhanh USB-C & MagSafe 25W',
    'Tần số quét': '60Hz',
    'Kết nối': '5G, Wi-Fi 7, Bluetooth 5.3, USB-C',
    'Hệ điều hành': 'iOS 18',
  }

  const { canonical, extras } = getCanonicalSpecs(specs)
  assert.equal(canonical.screen, specs['Màn hình'])
  assert.equal(canonical.chip, specs['Bộ xử lý'])
  assert.equal(canonical.ram, '8 GB')
  assert.equal(canonical.storage, '128 GB / 256 GB')
  assert.equal(canonical.battery, specs['Pin'])
  assert.equal(canonical.refreshRate, '60Hz')
  assert.equal(canonical.connectivity, '5G, Wi-Fi 7, Bluetooth 5.3, USB-C')

  assert.deepEqual(
    extras.map((item) => item.label),
    ['Camera', 'Hệ điều hành'],
  )
})

test('getCanonicalSpecs infers refreshRate from screen text for tablets and bands', () => {
  const ipad = getCanonicalSpecs({
    'Màn hình': '11 inch Liquid Retina IPS LCD (2360 x 1640), 60Hz, 500 nits',
    'Bộ xử lý': 'Apple A16',
    RAM: '6 GB',
    Pin: '28.93 Wh (sử dụng lên đến 10 giờ Wi-Fi)',
  })
  assert.equal(ipad.canonical.refreshRate, '60Hz')
})

test('getCanonicalSpecs still supports legacy English keys and array connectivity', () => {
  const { canonical, extras } = getCanonicalSpecs({
    screen: '6.9 inch OLED',
    refreshRate: '120Hz',
    chip: 'Snapdragon 8 Elite',
    ram: '12 GB',
    storage: '256 GB',
    battery: '5000 mAh',
    connectivity: ['5G', 'Wi-Fi 7', '5G'],
    os: 'Android 15',
  })
  assert.equal(canonical.screen, '6.9 inch OLED')
  assert.equal(canonical.connectivity, '5G, Wi-Fi 7')
  assert.equal(extras.length, 1)
  assert.equal(extras[0].label, 'Hệ điều hành')
})

test('extractProductHighlights and extractQuickSpecs produce useful pills for seeded products', () => {
  const laptop = {
    specifications: {
      CPU: 'Intel Core i5-1335U',
      RAM: '8 GB / 16 GB DDR4',
      'Ổ cứng': '512 GB M.2 NVMe PCIe 4.0 SSD',
      'Màn hình': '15.6 inch Full HD (1920 x 1080) IPS-level, 60Hz, 250 nits',
      'Tần số quét': '60Hz',
      Pin: '42 Wh, 3-cell Li-ion',
    },
  }
  assert.deepEqual(extractProductHighlights(laptop), ['15.6 inch', 'RAM 8 GB / 16 GB', '60Hz'])

  const quickSpecs = extractQuickSpecs(laptop)
  assert.equal(quickSpecs.length, 4)
  assert.equal(quickSpecs[0].label, 'Màn hình')
  assert.equal(quickSpecs[1].label, 'Vi xử lý')
  assert.equal(quickSpecs[2].label, 'RAM')
  assert.equal(quickSpecs[3].label, 'Pin & Sạc')

  const charger = {
    specifications: {
      'Loại sản phẩm': 'Củ sạc nhanh USB-C Power Delivery',
      'Công suất': '20 W',
      'Kết nối': '1 cổng USB-C',
    },
  }
  assert.ok(extractProductHighlights(charger).length >= 2)
  assert.ok(extractQuickSpecs(charger).some((s) => s.label === 'Công suất'))
})

test('readConnectivityList splits delimiters and deduplicates case-insensitively', () => {
  assert.deepEqual(readConnectivityList('5G, Wi-Fi 7 · 5g / USB-C'), ['5G', 'Wi-Fi 7', 'USB-C'])
})

test('resolveColorSwatchHex prefers explicit hex and maps Vietnamese finish names', () => {
  assert.equal(resolveColorSwatchHex('Đen', '#112233'), '#112233')
  assert.equal(resolveColorSwatchHex('Titan đen', null), '#1E293B')
  assert.equal(resolveColorSwatchHex('Titan bạc xanh', null), '#7DA0B8')
  assert.equal(resolveColorSwatchHex('Xanh dương', null), '#2563EB')
  assert.equal(resolveColorSwatchHex('Tím', null), '#8B5CF6')
  assert.equal(resolveColorSwatchHex('Đỏ', null), '#DC2626')
  assert.equal(resolveColorSwatchHex('Màu lạ không rõ', null), '#64748B')
})

test('parseMaxCapacityToGb extracts highest option from multi-value RAM/storage strings', () => {
  assert.equal(parseMaxCapacityToGb('8 GB / 16 GB DDR4'), 16)
  assert.equal(parseMaxCapacityToGb('16 GB / 32 GB LPDDR5X'), 32)
  assert.equal(parseMaxCapacityToGb('512 GB / 1 TB M.2 NVMe'), 1024)
  assert.equal(parseMaxCapacityToGb('không có'), 0)
})

test('parseComparableBattery detects mAh, Wh, and hours accurately', () => {
  assert.deepEqual(parseComparableBattery('5.110 mAh, sạc nhanh 120W'), { unit: 'mAh', value: 5110 })
  assert.deepEqual(parseComparableBattery('300 mAh (40 mm) / 425 mAh (44 mm)'), { unit: 'mAh', value: 425 })
  assert.deepEqual(parseComparableBattery('28.93 Wh (lên đến 10 giờ)'), { unit: 'Wh', value: 28.93 })
  assert.deepEqual(parseComparableBattery('Xem video lên đến 26 giờ (trực tuyến 21 giờ)'), { unit: 'hours', value: 26 })
  assert.equal(parseComparableBattery('Không rõ'), null)
})
