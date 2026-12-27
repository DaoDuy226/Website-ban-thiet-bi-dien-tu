import { apiClient } from '../api/client.js'

export const CHAT_MESSAGE_LIMIT = 1000
export const CHAT_MAX_TURNS = 10
export const CHAT_HISTORY_LIMIT = CHAT_MAX_TURNS * 2
export const CHAT_HISTORY_ITEM_MAX_LENGTH = 2000
export const CHAT_TIMEOUT_MS = 30000

const ALLOWED_ROLES = new Set(['user', 'assistant'])

function createChatError(code, message) {
  const error = new Error(message)
  error.code = code
  return error
}

export function buildChatPayload(message, history = []) {
  const trimmed = typeof message === 'string' ? message.trim() : ''
  if (!trimmed) {
    throw createChatError('CHAT_VALIDATION_ERROR', 'Vui lòng nhập câu hỏi.')
  }
  if (trimmed.length > CHAT_MESSAGE_LIMIT) {
    throw createChatError('CHAT_VALIDATION_ERROR', `Câu hỏi tối đa ${CHAT_MESSAGE_LIMIT} ký tự.`)
  }

  const sanitized = []
  if (Array.isArray(history)) {
    for (const item of history) {
      if (!item || typeof item !== 'object') continue
      if (!ALLOWED_ROLES.has(item.role)) continue
      if (typeof item.content !== 'string') continue
      const content = item.content.trim().slice(0, CHAT_HISTORY_ITEM_MAX_LENGTH)
      if (!content) continue
      sanitized.push({ role: item.role, content })
    }
  }

  const recent = sanitized.slice(-CHAT_HISTORY_LIMIT)
  while (recent.length > 0 && recent[0].role !== 'user') {
    recent.shift()
  }

  return { message: trimmed, history: recent }
}

export async function sendChatMessage(message, history = [], { signal, client = apiClient } = {}) {
  const payload = buildChatPayload(message, history)
  const { data } = await client.post('/chat', payload, {
    signal,
    timeout: CHAT_TIMEOUT_MS,
    skipAuth: true,
  })
  const reply = typeof data?.reply === 'string' ? data.reply.trim() : ''
  if (!reply) {
    throw createChatError('CHAT_EMPTY_REPLY', 'Trợ lý không trả lời được câu này, bạn thử hỏi cách khác nhé.')
  }
  return reply
}

export function getChatErrorMessage(error) {
  if (error?.code === 'CHAT_VALIDATION_ERROR') {
    return error.message
  }

  const status = error?.response?.status
  const problem = error?.response?.data
  const code = problem?.code || error?.code
  const detail = typeof problem?.detail === 'string' ? problem.detail.trim() : ''

  if (error?.code === 'ECONNABORTED' || error?.code === 'ETIMEDOUT' || status === 504 || code === 'CHAT_TIMEOUT') {
    return 'Trợ lý phản hồi quá lâu, vui lòng thử lại.'
  }

  if (status === 429) {
    if (code === 'CHAT_QUOTA_EXCEEDED') {
      return detail || 'Trợ lý tư vấn đang quá tải, vui lòng thử lại sau ít phút.'
    }
    const retryAfter = Number.parseInt(error.response?.headers?.['retry-after'], 10)
    if (Number.isInteger(retryAfter) && retryAfter > 0) {
      return `Bạn đã gửi quá nhiều yêu cầu. Vui lòng đợi khoảng ${retryAfter} giây rồi thử lại.`
    }
    return 'Bạn đã gửi quá nhiều yêu cầu. Vui lòng đợi một lát rồi thử lại.'
  }

  if (status === 400) {
    const fieldErrors = Object.values(problem?.errors ?? {}).flat().filter(Boolean).join(' ')
    return fieldErrors || detail || 'Câu hỏi hoặc lịch sử hội thoại không hợp lệ. Vui lòng kiểm tra lại.'
  }

  if (status === 503 || code === 'CHAT_NOT_CONFIGURED' || code === 'CHAT_INVALID_KEY') {
    return 'Trợ lý tư vấn tạm thời chưa sẵn sàng. Vui lòng thử lại sau.'
  }

  if (code === 'CHAT_EMPTY_REPLY') {
    return detail || 'Trợ lý không trả lời được câu này, bạn thử hỏi cách khác nhé.'
  }

  if (status >= 500) {
    return detail || 'Dịch vụ trợ lý đang gặp sự cố, vui lòng thử lại sau.'
  }

  if (!error?.response) {
    return 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra mạng và thử lại.'
  }

  return 'Chưa nhận được phản hồi. Bạn có thể thử lại.'
}
