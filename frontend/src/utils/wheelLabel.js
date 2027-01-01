const SMALL = 12
const BIG = 27
const CHAR_WIDTH = 0.62
const TOP = 97
const GAP = 3

function wrap(text, maxLines, maxChars) {
  const lines = []
  for (const word of text.split(/\s+/).filter(Boolean)) {
    const last = lines.at(-1)
    if (last && `${last} ${word}`.length <= maxChars) lines[lines.length - 1] = `${last} ${word}`
    else lines.push(word)
  }
  const kept = lines.slice(0, maxLines)
  if (lines.length > maxLines) kept[maxLines - 1] += '…'
  return kept.map((line) => line.length > maxChars + 1 ? `${line.slice(0, maxChars)}…` : line)
}

// 'Giảm 50.000đ' -> dòng nhỏ 'Giảm' và dòng lớn '50K'. Tên không có mức giảm thì chỉ xuống dòng.
export function wheelLabelLines(label) {
  const match = label.trim().match(/^(.*?)\s*(\d[\d.,]*)\s*(%|đ|₫)$/iu)
  if (!match) return wrap(label, 3, 9).map((text) => ({ text, big: false }))
  const [, prefix, number, unit] = match
  const value = unit === '%' ? 0 : Number(number.replace(/[.,]/g, ''))
  let amount = number + unit
  if (value >= 1e6 && value % 1e5 === 0) amount = `${String(value / 1e6).replace('.', ',')}TR`
  else if (value >= 1000 && value < 1e6 && value % 1000 === 0) amount = `${value / 1000}K`
  return [
    ...wrap(prefix, 2, 14).map((text) => ({ text, big: false })),
    { text: amount, big: true },
  ]
}

// Xếp các dòng từ mép vòng quay vào tâm, thu nhỏ chữ để không tràn khỏi ô.
export function layoutWheelLabel(label, slice) {
  const spread = 2 * Math.tan(Math.min(slice / 2, 50) * Math.PI / 180)
  let top = TOP
  return wheelLabelLines(label).map(({ text, big }) => {
    const wanted = big ? BIG : SMALL
    const width = (top - wanted) * spread - 8
    const size = Math.min(wanted, width / (text.length * CHAR_WIDTH))
    const distance = top - size / 2
    top -= size + GAP
    return { text, big, size, distance }
  })
}

// Admin chọn được màu ô bất kỳ, nên chữ tự đổi sang màu tối khi nền sáng.
export function wheelInk(colorHex) {
  const [r, g, b] = [1, 3, 5].map((start) => {
    const value = parseInt(colorHex.slice(start, start + 2), 16) / 255
    return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4
  })
  return 0.2126 * r + 0.7152 * g + 0.0722 * b > 0.3 ? '#132241' : '#fff'
}
