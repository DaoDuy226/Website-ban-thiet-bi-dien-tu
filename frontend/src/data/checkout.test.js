import assert from 'node:assert/strict'
import test from 'node:test'
import { needsCheckoutRefresh } from './checkout.js'

test('price, Flash Sale and cart conflicts invalidate the checkout quote', () => {
  for (const code of ['PRICE_CHANGED', 'FLASH_SALE_CHANGED', 'CHECKOUT_CHANGED', 'CART_CHANGED',
    'CART_EMPTY', 'PRODUCT_UNAVAILABLE', 'INSUFFICIENT_STOCK']) {
    assert.equal(needsCheckoutRefresh(code), true, code)
  }
  assert.equal(needsCheckoutRefresh('COUPON_UNAVAILABLE'), false)
  assert.equal(needsCheckoutRefresh(undefined), false)
})
