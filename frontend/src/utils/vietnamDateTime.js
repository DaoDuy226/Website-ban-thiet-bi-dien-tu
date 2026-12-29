export const vietnamTimeZone = 'Asia/Ho_Chi_Minh'
const minuteInVietnam = new Intl.DateTimeFormat('sv-SE', {
  timeZone: vietnamTimeZone,
  dateStyle: 'short',
  timeStyle: 'short',
})

export function toVietnamMinute(value) {
  if (value == null || value === '') return ''
  const date = new Date(value)
  return Number.isFinite(date.getTime()) ? minuteInVietnam.format(date).replace(' ', 'T') : ''
}

export function fromVietnamMinute(value) {
  if (!/^\d{4}-\d{2}-\d{2}T(?:[01]\d|2[0-3]):[0-5]\d$/.test(value) || value.startsWith('0000')) return null
  const date = new Date(value + ':00+07:00')
  return toVietnamMinute(date) === value ? date.toISOString() : null
}

export function scheduleInstant(value, originalValue) {
  return value && value === toVietnamMinute(originalValue) ? originalValue : fromVietnamMinute(value)
}
