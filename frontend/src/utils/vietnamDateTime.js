export const vietnamTimeZone = 'Asia/Ho_Chi_Minh'
const minuteInVietnam = new Intl.DateTimeFormat('en-GB', {
  timeZone: vietnamTimeZone,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

export function toVietnamMinute(value) {
  if (value == null || value === '') return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  const parts = Object.fromEntries(minuteInVietnam.formatToParts(date).map((part) => [part.type, part.value]))
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`
}

export function fromVietnamMinute(value) {
  if (!/^\d{4}-\d{2}-\d{2}T(?:[01]\d|2[0-3]):[0-5]\d$/.test(value) || value.startsWith('0000')) return null
  const date = new Date(value + ':00+07:00')
  return toVietnamMinute(date) === value ? date.toISOString() : null
}

export function scheduleInstant(value, originalValue) {
  return value && value === toVietnamMinute(originalValue) ? originalValue : fromVietnamMinute(value)
}
