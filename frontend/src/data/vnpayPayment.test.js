import assert from 'node:assert/strict'
import test from 'node:test'
import { vnpayGatewaySettings, vnpayPaymentView } from './vnpayPayment.js'

const sandbox = 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html'
const production = 'https://payments.example.com/vpcpay.html'
const deadline = Date.parse('2027-01-01T00:15:00Z')
const pending = { paymentStatus: 'unpaid', orderStatus: 'pending_payment', paymentExpiresAt: '2027-01-01T00:15:00Z' }

test('only the configured HTTPS gateway can receive a payment redirect', () => {
  const defaults = vnpayGatewaySettings()
  assert.equal(defaults.isSandbox, true)
  assert.equal(defaults.paymentUrl(sandbox + '?vnp_Amount=100'), sandbox + '?vnp_Amount=100')
  const custom = vnpayGatewaySettings(production)
  assert.equal(custom.isSandbox, false)
  assert.equal(vnpayGatewaySettings('https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html').isSandbox, true)
  assert.equal(custom.paymentUrl(production + '?ref=order'), production + '?ref=order')
  for (const url of [undefined, sandbox, 'http://payments.example.com/vpcpay.html', 'https://payments.example.com/other',
    'https://payments.example.com.evil.test/vpcpay.html', 'https://user@payments.example.com/vpcpay.html']) {
    assert.equal(custom.paymentUrl(url), null)
  }
  assert.equal(vnpayGatewaySettings('http://payments.example.com').enabled, false)
  assert.equal(vnpayGatewaySettings(production + '?ref=test').enabled, false)
})

test('an unpaid pending order can be paid only before its known deadline', () => {
  assert.equal(vnpayPaymentView(pending, deadline - 1).canPay, true)
  assert.equal(vnpayPaymentView(pending, deadline).canPay, false)
  assert.equal(vnpayPaymentView(pending, deadline).status, 'expired')
  assert.equal(vnpayPaymentView({ ...pending, paymentExpiresAt: null }, deadline - 1).canPay, false)
})

test('late payment keeps the cancelled state distinct from a normal success', () => {
  const late = { ...pending, orderStatus: 'cancelled', paymentStatus: 'paid' }
  assert.deepEqual(vnpayPaymentView(late, deadline), { status: 'latePayment', canPay: false, payable: false })
  assert.equal(vnpayPaymentView({ ...pending, paymentStatus: 'paid' }, deadline).status, 'paid')
  assert.equal(vnpayPaymentView({ ...pending, orderStatus: 'cancelled' }, deadline).status, 'cancelled')
})
