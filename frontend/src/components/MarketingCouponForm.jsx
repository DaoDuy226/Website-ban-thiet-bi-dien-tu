import { useEffect, useRef, useState } from 'react'
import { couponDraft, couponTypes, validateCoupon } from '../data/marketingCoupons'
import { couponRequestError, saveCoupon } from '../services/marketingCoupons'

function Field({ name, label, help, errors, children }) {
  const error = errors[name]
  const id = 'mkt-coupon-' + name
  return (
    <div className="mkt-field">
      <label htmlFor={id}>{label}</label>
      {children({
        id,
        'aria-invalid': Boolean(error),
        'aria-describedby': [help && id + '-help', error && id + '-error'].filter(Boolean).join(' ') || undefined,
      })}
      {help && <small id={id + '-help'}>{help}</small>}
      {error && <small className="mkt-field-error" id={id + '-error'}>{error}</small>}
    </div>
  )
}

export default function MarketingCouponForm({ coupon, onCancel, onSaved }) {
  const [draft, setDraft] = useState(() => couponDraft(coupon))
  const [errors, setErrors] = useState({})
  const [requestError, setRequestError] = useState('')
  const [saving, setSaving] = useState(false)
  const savingRef = useRef(false)
  const formRef = useRef(null)
  useEffect(() => { formRef.current.querySelector('#mkt-coupon-code')?.focus() }, [])

  const isPercent = draft.discountType === 'percent'

  function field(name) {
    return {
      value: draft[name],
      onChange: (event) => {
        const { value } = event.target
        setDraft((current) => ({ ...current, [name]: value }))
        setErrors((current) => ({ ...current, [name]: undefined }))
        setRequestError('')
      },
    }
  }

  function showErrors(nextErrors) {
    setErrors(nextErrors)
    const first = Object.keys(nextErrors)[0]
    window.requestAnimationFrame(() => {
      document.getElementById('mkt-coupon-' + first)?.focus()
    })
  }

  async function save(event) {
    event.preventDefault()
    if (savingRef.current) return
    setRequestError('')
    const validation = validateCoupon(draft, coupon)
    if (Object.keys(validation.errors).length) {
      showErrors(validation.errors)
      return
    }

    savingRef.current = true
    setSaving(true)
    setErrors({})
    try {
      onSaved(await saveCoupon(coupon?.id, validation.values))
    } catch (error) {
      const problem = error.response?.data
      const message = couponRequestError(error, 'Chưa lưu được mã giảm giá. Vui lòng thử lại.')
      if (problem?.code === 'COUPON_CODE_TAKEN') {
        showErrors({ code: message })
      } else if (problem?.code === 'COUPON_USAGE_LIMIT_CONFLICT') {
        showErrors({ usageLimit: message })
      } else {
        const fields = Object.fromEntries(Object.entries(problem?.errors ?? {}).flatMap(([key, messages]) => {
          const name = Object.keys(draft).find((fieldName) => fieldName.toLowerCase() === key.replace(/^\$\./, '').toLowerCase())
          return name && Array.isArray(messages) && messages.length ? [[name, messages.join(' ')]] : []
        }))
        if (Object.keys(fields).length) showErrors(fields)
        setRequestError(message)
      }
    } finally {
      savingRef.current = false
      setSaving(false)
    }
  }

  return (
    <section className="adm-card mkt-editor" aria-labelledby="mkt-editor-heading">
      <div className="adm-card-heading">
        <h2 id="mkt-editor-heading">{coupon ? 'Chỉnh sửa ' + coupon.code : 'Tạo mã giảm giá'}</h2>
        <span className="adm-muted">Thời gian theo giờ Việt Nam</span>
      </div>
      <form ref={formRef} noValidate onSubmit={save}>
        <fieldset className="mkt-fields" disabled={saving} aria-busy={saving}>
          <Field name="code" label="Mã giảm giá" errors={errors}>
            {(attrs) => <input {...attrs} {...field('code')} maxLength={50} required autoCapitalize="characters" autoComplete="off" />}
          </Field>
          <Field name="description" label="Mô tả (tùy chọn)" errors={errors}>
            {(attrs) => <input {...attrs} {...field('description')} maxLength={300} />}
          </Field>
          <Field name="discountType" label="Loại giảm giá" errors={errors}>
            {(attrs) => (
              <select {...attrs} {...field('discountType')}>
                {Object.entries(couponTypes).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </select>
            )}
          </Field>
          <Field name="discountValue" label={isPercent ? 'Giá trị giảm (%)' : 'Giá trị giảm (₫)'} errors={errors}>
            {(attrs) => <input type="number" min={1} max={isPercent ? 100 : undefined} step={1} required {...attrs} {...field('discountValue')} />}
          </Field>
          {isPercent && (
            <Field name="maxDiscountAmount" label="Giảm tối đa (₫)" help="Để trống nếu không giới hạn." errors={errors}>
              {(attrs) => <input type="number" min={1} step={1} {...attrs} {...field('maxDiscountAmount')} />}
            </Field>
          )}
          <Field name="minOrderAmount" label="Đơn tối thiểu (₫)" help="Để trống hoặc nhập 0 nếu không yêu cầu." errors={errors}>
            {(attrs) => <input type="number" min={0} step={1} {...attrs} {...field('minOrderAmount')} />}
          </Field>
          <Field name="startsAt" label="Bắt đầu" errors={errors}>
            {(attrs) => <input type="datetime-local" required {...attrs} {...field('startsAt')} />}
          </Field>
          <Field name="endsAt" label="Kết thúc" errors={errors}>
            {(attrs) => <input type="datetime-local" required {...attrs} {...field('endsAt')} />}
          </Field>
          <Field name="usageLimit" label="Giới hạn lượt dùng" help="Để trống nếu không giới hạn." errors={errors}>
            {(attrs) => <input type="number" min={1} step={1} {...attrs} {...field('usageLimit')} />}
          </Field>
          <label className="mkt-check">
            <input type="checkbox" checked={draft.isActive} onChange={(event) => setDraft({ ...draft, isActive: event.target.checked })} />
            Bật mã giảm giá
          </label>
        </fieldset>
        {requestError && <p className="adm-message adm-message-error" role="alert">{requestError}</p>}
        {!requestError && Object.values(errors).some(Boolean) && (
          <p className="adm-message adm-message-error" role="alert">Kiểm tra các trường được đánh dấu trước khi lưu.</p>
        )}
        <div className="mkt-form-actions">
          <button className="adm-button adm-button-outline" type="button" disabled={saving} onClick={onCancel}>Hủy</button>
          <button className="adm-button" type="submit" disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu mã giảm giá'}</button>
        </div>
      </form>
    </section>
  )
}
