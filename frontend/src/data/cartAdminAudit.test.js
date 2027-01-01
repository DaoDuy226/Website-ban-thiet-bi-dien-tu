import assert from 'node:assert/strict'
import { test } from 'node:test'
import { checkoutAccessError, checkoutPreconditions } from './checkout.js'
import { buildVnpayRetryPayload, shouldPollVnpay, vnpayRequestMessage } from './vnpayPayment.js'
import { bannerImagePreview, validateBannerUpload } from './bannerValidation.js'

test('checkout protects the total with or without a coupon', () => {
  assert.deepEqual(checkoutPreconditions('12', 790000), {
    cartVersion: '12', expectedTotalAmount: 790000, couponCode: null,
  })
  assert.equal(checkoutPreconditions('12', 690000, 'SALE').couponCode, 'SALE')
  assert.equal(checkoutPreconditions(undefined, 0), null)
  assert.equal(checkoutPreconditions('12', NaN), null)
  assert.notEqual(checkoutAccessError(401), checkoutAccessError(403))
})

test('VNPay polls only pending orders and explains known payment errors', () => {
  const pending = { paymentMethod: 'vnpay', orderStatus: 'pending_payment', paymentStatus: 'unpaid' }
  assert.equal(shouldPollVnpay(pending), true)
  assert.equal(shouldPollVnpay({ ...pending, paymentStatus: 'paid' }), false)
  assert.equal(shouldPollVnpay({ ...pending, orderStatus: 'cancelled' }), false)
  assert.equal(shouldPollVnpay({ ...pending, paymentMethod: 'cod' }), false)
  assert.match(vnpayRequestMessage(409, 'PAYMENT_RETRY_UNAVAILABLE'), /Không thể mở thêm phiên/)
  assert.deepEqual(
    buildVnpayRetryPayload({
      shippingAddress: { recipientName: 'A', phone: '0900000000', addressLine: 'HCM' },
      note: 'Gọi trước',
      items: [{ variantId: 7, quantity: 2, productName: 'Phone' }],
      totalAmount: 15000000,
    }),
    {
      cartVersion: 'retry',
      paymentMethod: 'vnpay',
      shippingAddress: { recipientName: 'A', phone: '0900000000', addressLine: 'HCM' },
      note: 'Gọi trước',
      items: [{ variantId: 7, quantity: 2 }],
      couponCode: null,
      expectedTotalAmount: 15000000,
    },
  )
})

test('VNPay replay preserves a wallet voucher reference when the original order used one', () => {
  const order = { walletClaimId: 17, couponCode: 'WALLET17', totalAmount: 880000, items: [] }
  const payload = buildVnpayRetryPayload(order)
  assert.equal(payload.walletClaimId, 17)
  assert.equal(payload.couponCode, 'WALLET17')
  assert.equal(payload.expectedTotalAmount, 880000)
})

test('banner previews use the API host for uploads and keep external image URLs', () => {
  const api = 'https://localhost:7140/api'
  const page = 'https://localhost:5173/admin/banners'
  assert.equal(bannerImagePreview('/uploads/banners/logo.png', api, page), 'https://localhost:7140/uploads/banners/logo.png')
  assert.equal(bannerImagePreview('/uploads/banners/logo.png', '/api', page), 'https://localhost:5173/uploads/banners/logo.png')
  assert.equal(bannerImagePreview('https://example.test/banner.png', api, page), 'https://example.test/banner.png')
  assert.equal(bannerImagePreview('/uploads//banners/logo.png', api, page), undefined)
  assert.equal(bannerImagePreview('/products', api, page), undefined)
  assert.equal(validateBannerUpload({ size: 5 * 1024 * 1024, type: 'image/png' }), '')
  assert.match(validateBannerUpload({ size: 5 * 1024 * 1024 + 1, type:'image/png' }), /5 MB/)
  assert.match(validateBannerUpload({ size: 12, type:'image/gif' }), /JPG/)
})
