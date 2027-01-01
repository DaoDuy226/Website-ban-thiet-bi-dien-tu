import assert from 'node:assert/strict'
import test from 'node:test'
import { layoutWheelLabel, wheelInk, wheelLabelLines } from './wheelLabel.js'

const texts = (label) => wheelLabelLines(label).map((line) => line.text)

test('tách mức giảm thành dòng lớn', () => {
  assert.deepEqual(wheelLabelLines('Giảm 50.000đ'), [{ text: 'Giảm', big: false }, { text: '50K', big: true }])
  assert.deepEqual(texts('Giải đặc biệt 500.000đ'), ['Giải đặc biệt', '500K'])
  assert.deepEqual(texts('Giảm 12,5%'), ['Giảm', '12,5%'])
  assert.deepEqual(texts('Giảm 1.500.000đ'), ['Giảm', '1,5TR'])
  assert.deepEqual(texts('Giảm 55.500đ'), ['Giảm', '55.500đ'])
})

test('tên không có mức giảm được xuống dòng và rút gọn', () => {
  assert.deepEqual(texts('Chúc bạn may mắn lần sau'), ['Chúc bạn', 'may mắn', 'lần sau'])
  assert.equal(texts('a '.repeat(50)).length, 3)
  assert.ok(texts('x'.repeat(100))[0].length <= 10)
})

test('chữ nằm gọn trong ô với mọi số ô admin có thể bật', () => {
  for (let count = 1; count <= 8; count += 1) {
    for (const label of ['Giải đặc biệt 500.000đ', 'Giảm 1.500.000đ', 'Chúc bạn may mắn lần sau', 'x'.repeat(100)]) {
      for (const { text, size, distance } of layoutWheelLabel(label, 360 / count)) {
        const room = 2 * (distance - size / 2) * Math.tan(Math.min(180 / count, 50) * Math.PI / 180)
        assert.ok(size > 4 && distance - size / 2 > 25, `${count} ô: ${text}`)
        assert.ok(text.length * 0.62 * size <= room, `${count} ô: ${text}`)
      }
    }
  }
})

test('màu chữ tương phản với màu ô', () => {
  assert.equal(wheelInk('#1D5CE8'), '#fff')
  assert.equal(wheelInk('#ffe9a0'), '#132241')
})
