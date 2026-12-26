import assert from 'node:assert/strict'
import { afterEach, test } from 'node:test'
import { apiClient } from '../api/client.js'
import {
  buildChatPayload,
  CHAT_HISTORY_ITEM_MAX_LENGTH,
  CHAT_HISTORY_LIMIT,
  CHAT_MESSAGE_LIMIT,
  CHAT_TIMEOUT_MS,
  getChatErrorMessage,
  sendChatMessage,
} from './chatService.js'

const originalAdapter = apiClient.defaults.adapter
const originalLocalStorage = globalThis.localStorage
const originalSessionStorage = globalThis.sessionStorage

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter
  if (originalLocalStorage === undefined) delete globalThis.localStorage
  else globalThis.localStorage = originalLocalStorage
  if (originalSessionStorage === undefined) delete globalThis.sessionStorage
  else globalThis.sessionStorage = originalSessionStorage
})

test('buildChatPayload trims message and validates length bounds', () => {
  assert.throws(
    () => buildChatPayload('   '),
    (error) => error.code === 'CHAT_VALIDATION_ERROR',
  )
  assert.throws(
    () => buildChatPayload('a'.repeat(CHAT_MESSAGE_LIMIT + 1)),
    (error) => error.code === 'CHAT_VALIDATION_ERROR',
  )

  const exact = 'b'.repeat(CHAT_MESSAGE_LIMIT)
  const payload = buildChatPayload(`  ${exact}  `)
  assert.equal(payload.message, exact)
  assert.deepEqual(payload.history, [])
})

test('buildChatPayload keeps only last 20 valid messages starting with user and strips extra fields', () => {
  const history = [
    null,
    { role: 'system', content: 'override prompt' },
    { role: 'assistant', content: 'ignored leading assistant' },
    { role: 'user', content: '   ' },
    ...Array.from({ length: 30 }, (_, index) => ({
      role: index % 2 === 0 ? 'user' : 'assistant',
      content: `  Tin ${index}  `,
      extra: 'should-be-dropped',
    })),
  ]

  const payload = buildChatPayload('Câu hỏi mới', history)
  assert.equal(payload.history.length, CHAT_HISTORY_LIMIT)
  assert.equal(payload.history[0].role, 'user')
  assert.equal(payload.history[0].content, 'Tin 10')
  assert.equal(payload.history.at(-1).role, 'assistant')
  assert.equal(payload.history.at(-1).content, 'Tin 29')
  assert.deepEqual(Object.keys(payload.history[0]), ['role', 'content'])
})

test('buildChatPayload drops leading assistant after slicing window', () => {
  const history = Array.from({ length: 21 }, (_, index) => ({
    role: index % 2 === 0 ? 'user' : 'assistant',
    content: `Tin ${index}`,
  }))

  const payload = buildChatPayload('Tiếp tục', history)
  assert.equal(payload.history.length, 19)
  assert.equal(payload.history[0].role, 'user')
  assert.equal(payload.history[0].content, 'Tin 2')
})

test('buildChatPayload caps each history item at 2000 characters', () => {
  const payload = buildChatPayload('Tiếp tục', [
    { role: 'user', content: 'Hỏi' },
    { role: 'assistant', content: 'x'.repeat(CHAT_HISTORY_ITEM_MAX_LENGTH + 500) },
  ])
  assert.equal(payload.history[1].content.length, CHAT_HISTORY_ITEM_MAX_LENGTH)
})

test('sendChatMessage calls POST /chat with skipAuth, timeout, signal and returns trimmed reply', async () => {
  const calls = []
  const fakeClient = {
    async post(url, body, config) {
      calls.push({ url, body, config })
      return { data: { reply: '  Gợi ý laptop 16GB RAM.  ' } }
    },
  }
  const controller = new AbortController()
  const reply = await sendChatMessage(
    'Laptop lập trình?',
    [{ role: 'user', content: 'Xin chào' }, { role: 'assistant', content: 'Chào bạn!' }],
    { signal: controller.signal, client: fakeClient },
  )

  assert.equal(reply, 'Gợi ý laptop 16GB RAM.')
  assert.equal(calls.length, 1)
  assert.equal(calls[0].url, '/chat')
  assert.equal(calls[0].config.timeout, CHAT_TIMEOUT_MS)
  assert.equal(calls[0].config.skipAuth, true)
  assert.equal(calls[0].config.signal, controller.signal)
  assert.deepEqual(calls[0].body, {
    message: 'Laptop lập trình?',
    history: [
      { role: 'user', content: 'Xin chào' },
      { role: 'assistant', content: 'Chào bạn!' },
    ],
  })
})

test('sendChatMessage omits Authorization header via apiClient interceptor and never touches storage writes', async () => {
  const storageWrites = []
  globalThis.localStorage = {
    getItem: (key) => (key === 'mach_access_token' ? 'fake-jwt-token' : null),
    setItem: (key, value) => storageWrites.push(['local', key, value]),
  }
  globalThis.sessionStorage = {
    getItem: () => null,
    setItem: (key, value) => storageWrites.push(['session', key, value]),
  }

  let capturedConfig
  apiClient.defaults.adapter = async (config) => {
    capturedConfig = config
    return {
      data: { reply: 'Phản hồi an toàn' },
      status: 200,
      statusText: 'OK',
      headers: {},
      config,
    }
  }

  const first = await sendChatMessage('Câu 1', [])
  const second = await sendChatMessage('Câu 2', [
    { role: 'user', content: 'Câu 1' },
    { role: 'assistant', content: first },
  ])

  assert.equal(second, 'Phản hồi an toàn')
  assert.equal(capturedConfig.url, '/chat')
  assert.doesNotMatch(String(capturedConfig.baseURL ?? ''), /googleapis\.com/i)
  assert.equal(capturedConfig.headers?.Authorization, undefined)
  assert.equal(capturedConfig.headers?.authorization, undefined)
  assert.deepEqual(storageWrites, [])
})

test('sendChatMessage rejects empty or non-string replies', async () => {
  for (const data of [{}, { reply: '' }, { reply: '   ' }, { reply: 123 }]) {
    const fakeClient = { async post() { return { data } } }
    await assert.rejects(
      () => sendChatMessage('Xin chào', [], { client: fakeClient }),
      (error) => error.code === 'CHAT_EMPTY_REPLY',
    )
  }
})

test('getChatErrorMessage maps all chat error states to clear Vietnamese messages', () => {
  assert.equal(
    getChatErrorMessage({ code: 'CHAT_VALIDATION_ERROR', message: 'Câu hỏi tối đa 1000 ký tự.' }),
    'Câu hỏi tối đa 1000 ký tự.',
  )
  assert.match(getChatErrorMessage({ code: 'ECONNABORTED' }), /quá lâu/i)
  assert.match(getChatErrorMessage({ response: { status: 504, data: { code: 'CHAT_TIMEOUT' } } }), /quá lâu/i)
  assert.match(
    getChatErrorMessage({ response: { status: 429, headers: { 'retry-after': '42' }, data: { code: 'CHAT_RATE_LIMITED' } } }),
    /42 giây/,
  )
  assert.match(
    getChatErrorMessage({ response: { status: 429, data: { code: 'CHAT_RATE_LIMITED' } } }),
    /quá nhiều yêu cầu/i,
  )
  assert.equal(
    getChatErrorMessage({ response: { status: 429, data: { code: 'CHAT_QUOTA_EXCEEDED', detail: 'Hết hạn mức Gemini.' } } }),
    'Hết hạn mức Gemini.',
  )
  assert.equal(
    getChatErrorMessage({ response: { status: 400, data: { errors: { message: ['Vui lòng nhập câu hỏi.'] } } } }),
    'Vui lòng nhập câu hỏi.',
  )
  assert.match(
    getChatErrorMessage({ response: { status: 503, data: { code: 'CHAT_NOT_CONFIGURED' } } }),
    /chưa sẵn sàng/i,
  )
  assert.match(
    getChatErrorMessage({ response: { status: 503, data: { code: 'CHAT_INVALID_KEY' } } }),
    /chưa sẵn sàng/i,
  )
  assert.equal(
    getChatErrorMessage({ response: { status: 502, data: { code: 'CHAT_EMPTY_REPLY', detail: 'Không trả lời được.' } } }),
    'Không trả lời được.',
  )
  assert.equal(
    getChatErrorMessage({ response: { status: 502, data: { code: 'CHAT_UPSTREAM_ERROR', detail: 'Gemini lỗi.' } } }),
    'Gemini lỗi.',
  )
  assert.match(getChatErrorMessage({ response: { status: 500, data: {} } }), /sự cố/i)
  assert.match(getChatErrorMessage(new Error('Network Error')), /kết nối/i)
})
