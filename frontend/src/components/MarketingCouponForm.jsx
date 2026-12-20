import { useEffect, useRef, useState } from 'react'
import { couponDraft, couponTypes, validateCoupon } from '../data/marketingCoupons'
import { savePreviewCoupon } from '../services/marketingCouponPreview'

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
      },
    }
  }

  function showErrors(nextErrors) {
    setErrors(nextErrors)
    const first = Object.keys(nextErrors)[0]
    formRef.current.querySelector('#mkt-coupon-' + first)?.focus()
  }

  function save(event) {
    event.preventDefault()
    const validation = validateCoupon(draft, coupon?.usedCount)
    if (Object.keys(validation.errors).length) {
      showErrors(validation.errors)
      return
    }
    const result = savePreviewCoupon(coupon?.id, validation.values)
    if (result.errors) {
      showErrors(result.errors)
      return
    }
    onSaved(result.coupon)
  }

  return (
    <section className="adm-card mkt-editor" aria-labelledby="mkt-editor-heading">
      <div className="adm-card-heading">
        <h2 id="mkt-editor-heading">{coupon ? 'Chỉnh sửa ' + coupon.code : 'Tạo mã giảm giá'}</h2>
        <span className="adm-muted">Thời gian theo giờ Việt Nam</span>
      </div>
      <form ref={formRef} noValidate onSubmit={save}>
        <div className="mkt-fields">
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
        </div>
        {Object.values(errors).some(Boolean) && (
          <p className="adm-message adm-message-error" role="alert">Kiểm tra các trường được đánh dấu trước khi lưu.</p>
        )}
        <div className="mkt-form-actions">
          <button className="adm-button adm-button-outline" type="button" onClick={onCancel}>Hủy</button>
          <button className="adm-button" type="submit">Lưu mã giảm giá</button>
        </div>
      </form>
    </section>
  )
}
