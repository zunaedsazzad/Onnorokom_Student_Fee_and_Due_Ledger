import { z } from 'zod'
import { dhakaLocalToIso, dhakaNowLocal } from '@/shared/lib/dhakaInput'
import { dhakaDate } from '@/shared/lib/time'
import { PAYMENT_METHODS } from './types'

const DAY_MS = 24 * 60 * 60 * 1000
const LOCAL_VALUE = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?$/

/**
 * Earliest and latest `datetime-local` values the server accepts (BR-10, BR-14): from yesterday
 * 00:00 to now, both as Dhaka wall-clock time. Bangladesh has no DST, so yesterday is now − 24 h.
 */
export function receivedAtRange(now: Date = new Date()): { min: string; max: string } {
  return { min: `${dhakaDate(new Date(now.getTime() - DAY_MS))}T00:00`, max: dhakaNowLocal(now) }
}

/**
 * The টাকা নাও form, mirroring the server rules (NFR-09); the server stays the authority.
 * `amount` accepts "1,500" as typed by a cashier. `receivedAt` empty means "now".
 */
export function paymentSchema(due: number, now: () => Date = () => new Date()) {
  return z
    .object({
      amount: z
        .string()
        .trim()
        .min(1, 'Amount is required.')
        .transform((value, ctx) => {
          const plain = value.replace(/,/g, '')
          const issue = (message: string) => {
            ctx.addIssue({ code: 'custom', message })
            return z.NEVER
          }
          if (!/^-?\d+(\.\d+)?$/.test(plain)) return issue('Amount must be a number.')
          const amount = Number(plain)
          if (!Number.isInteger(amount)) return issue('Amount must be a whole number of taka.')
          if (amount <= 0) return issue('Amount must be more than 0.')
          if (amount > due) return issue(`Amount ${amount} is more than the current due of ${due}.`)
          return amount
        }),
      receivedAt: z
        .string()
        .trim()
        .transform((value, ctx) => {
          if (value === '') return null
          if (!LOCAL_VALUE.test(value)) {
            ctx.addIssue({ code: 'custom', message: 'Enter a date and time.' })
            return z.NEVER
          }
          const { min, max } = receivedAtRange(now())
          const minute = value.slice(0, 16)
          if (minute > max) {
            ctx.addIssue({ code: 'custom', message: 'Received time cannot be in the future.' })
            return z.NEVER
          }
          if (minute < min) {
            ctx.addIssue({
              code: 'custom',
              message: 'Received time can only be today or yesterday.',
            })
            return z.NEVER
          }
          return dhakaLocalToIso(value)
        }),
      method: z.enum(PAYMENT_METHODS),
      transactionId: z.string(),
    })
    .transform((values, ctx) => {
      // EX-03: cash has no transaction id; every other method needs the provider's id.
      const id = values.transactionId.replace(/\s+/g, '').toUpperCase()
      if (values.method === 'Cash') return { ...values, transactionId: null }
      if (id === '') {
        ctx.addIssue({
          code: 'custom',
          path: ['transactionId'],
          message: 'Transaction id is required for this payment method.',
        })
        return z.NEVER
      }
      if (!TRANSACTION_ID.test(id)) {
        ctx.addIssue({
          code: 'custom',
          path: ['transactionId'],
          message: 'Transaction id can have letters, digits and - _ / . only, at most 64.',
        })
        return z.NEVER
      }
      return { ...values, transactionId: id }
    })
}

const TRANSACTION_ID = /^[A-Z0-9\-_/.]{1,64}$/

export type PaymentForm = z.input<ReturnType<typeof paymentSchema>>
export type PaymentValues = z.output<ReturnType<typeof paymentSchema>>

export const REASON_MIN = 5
export const REASON_MAX = 500

/** The reverse dialog's reason, mirroring the server (FR-RV-01). */
export const reversalSchema = z.object({
  reason: z
    .string()
    .trim()
    .min(REASON_MIN, `Give a reason of at least ${REASON_MIN} characters.`)
    .max(REASON_MAX, `Reason can be at most ${REASON_MAX} characters.`),
})

export type ReversalForm = z.input<typeof reversalSchema>
