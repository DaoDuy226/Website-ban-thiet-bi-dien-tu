import { MessageCircle, Send, X } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { apiClient } from '../api/client'
import './StoreChat.css'

const limit = 1000
const historyLimit = 20

export default function StoreChat() {
  const [open, setOpen] = useState(false)
  const [draft, setDraft] = useState('')
  const [history, setHistory] = useState([])
  const [question, setQuestion] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const request = useRef(null)
  const launcher = useRef(null)
  const input = useRef(null)
  const messages = useRef(null)

  useEffect(() => () => request.current?.abort(), [])
  useEffect(() => { if (open) input.current?.focus() }, [open])
  useEffect(() => {
    if (messages.current) messages.current.scrollTop = messages.current.scrollHeight
  }, [open, history, question, loading, error])

  function close() {
    setOpen(false)
    launcher.current?.focus()
  }

  async function send(message) {
    if (!message || message.length > limit || request.current) return
    const controller = new AbortController()
    request.current = controller
    setQuestion(message)
    setLoading(true)
    setError('')
    try {
      const { data } = await apiClient.post('/chat', {
        message, history: history.slice(-historyLimit),
      }, { signal: controller.signal, timeout: 30000, skipAuth: true })
      if (typeof data.reply !== 'string' || !data.reply.trim()) throw new Error('Empty reply')
      if (controller.signal.aborted) return
      setHistory((items) => [...items, { role: 'user', content: message }, { role: 'assistant', content: data.reply }])
      setQuestion('')
    } catch (failure) {
      if (controller.signal.aborted) return
      setError(failure.response?.status === 429
        ? 'Bạn đã gửi quá nhiều yêu cầu. Vui lòng đợi rồi thử lại.'
        : 'Chưa nhận được phản hồi. Bạn có thể thử lại.')
    } finally {
      if (request.current === controller) request.current = null
      if (!controller.signal.aborted) setLoading(false)
    }
  }

  function submit(event) {
    event.preventDefault()
    if (question || !draft.trim() || draft.length > limit || request.current) return
    void send(draft.trim())
    setDraft('')
  }

  return (
    <div className="store-chat" onKeyDown={(event) => { if (event.key === 'Escape' && open) close() }}>
      {open && (
        <section className="store-chat-panel" id="store-chat-panel" aria-labelledby="store-chat-title">
          <header className="d-flex align-items-center justify-content-between gap-2 p-3 border-bottom">
            <h2 id="store-chat-title" className="h6 mb-0">Tư vấn mua hàng</h2>
            <button className="btn btn-sm btn-outline-secondary" type="button" onClick={close} aria-label="Đóng chat"><X size={18} /></button>
          </header>
          <div className="store-chat-messages" role="log" aria-label="Hội thoại" ref={messages} tabIndex={0}>
            {!history.length && !question && <p>Bạn muốn tìm thiết bị nào?</p>}
            {history.map(({ role, content }, index) => (
              <p className={`store-chat-message store-chat-${role}`} key={index}><strong>{role === 'user' ? 'Bạn' : 'Trợ lý'}</strong>{content}</p>
            ))}
            {question && <p className="store-chat-message store-chat-user"><strong>Bạn</strong>{question}</p>}
            {loading && <p role="status">Trợ lý đang trả lời…</p>}
            {error && <div><p role="alert">{error}</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void send(question)}>Thử lại</button> <button className="btn btn-sm btn-link" type="button" onClick={() => { setDraft(question); setQuestion(''); setError(''); input.current?.focus() }}>Sửa câu hỏi</button></div>}
          </div>
          <form className="store-chat-form" onSubmit={submit}>
            <label htmlFor="store-chat-input" className="visually-hidden">Tin nhắn</label>
            <textarea id="store-chat-input" ref={input} className="form-control" rows={2} value={draft} aria-describedby="store-chat-count" aria-invalid={draft.length > limit} placeholder="Nhập câu hỏi"
              onChange={(event) => setDraft(event.target.value)} onKeyDown={(event) => {
                if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) submit(event)
              }} />
            <button type="submit" className="btn btn-primary" aria-label="Gửi tin nhắn" disabled={loading || Boolean(question) || !draft.trim() || draft.length > limit}><Send size={18} /></button>
            <small id="store-chat-count" className={draft.length > limit ? 'text-danger' : 'text-secondary'}>{draft.length}/{limit} ký tự</small>
          </form>
        </section>
      )}
      <button ref={launcher} type="button" className="btn btn-primary store-chat-launcher" aria-expanded={open} aria-controls={open ? 'store-chat-panel' : undefined} aria-label={open ? 'Thu gọn chat tư vấn' : 'Mở chat tư vấn'} onClick={() => open ? close() : setOpen(true)}>
        <MessageCircle aria-hidden="true" size={25} />
      </button>
    </div>
  )
}
