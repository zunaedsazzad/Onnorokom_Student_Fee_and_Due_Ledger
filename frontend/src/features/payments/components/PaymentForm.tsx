import { zodResolver } from '@hookform/resolvers/zod'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { useBranches } from '@/features/branches/api'
import { reportKeys } from '@/features/reports/api'
import { studentKeys } from '@/features/students/api'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { useIdempotencyKey } from '@/shared/hooks/useIdempotencyKey'
import { Button } from '@/shared/ui/Button'
import { Field } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { Money } from '@/shared/ui/Money'
import { recordPayment, type RecordPaymentVariables } from '../api'
import {
  paymentSchema,
  receivedAtRange,
  type PaymentForm as FormValues,
  type PaymentValues,
} from '../schema'
import type { RecordPaymentResult } from '../types'

const FIELDS = ['amount', 'receivedAt'] as const

interface Props {
  studentId: string
  due: number
  /** The branch in the top dropdown: it takes the money and issues the receipt (FR-PY-05). */
  branchId: string
}

/**
 * The টাকা নাও form (FR-SD-04, FR-SD-07). The button locks while the request runs and each payload
 * carries one Idempotency-Key, so a double-click or a retry never charges twice (FR-UI-02).
 */
export function PaymentForm({ studentId, due, branchId }: Props) {
  const schema = useMemo(() => paymentSchema(due), [due])
  const form = useForm<FormValues, unknown, PaymentValues>({
    resolver: zodResolver(schema),
    defaultValues: { amount: '', receivedAt: '' },
  })
  const { errors } = form.formState
  const idempotency = useIdempotencyKey()
  const [lastPayment, setLastPayment] = useState<RecordPaymentResult | null>(null)
  const branch = useBranches().data?.find((b) => b.id === branchId)
  const range = receivedAtRange()

  const pay = useApiMutation<RecordPaymentResult, RecordPaymentVariables, FormValues>({
    mutationFn: recordPayment,
    // The ledger, the student list and any report built on them (FR-SD-06).
    invalidate: [studentKeys.all, reportKeys.all],
    successMessage: (result) => `Receipt ${result.receiptNo} issued`,
    onSuccess: (result) => {
      idempotency.reset()
      form.reset()
      setLastPayment(result)
    },
    form: { setError: form.setError, fields: FIELDS },
  })

  const onSubmit = form.handleSubmit((values) => {
    const body = { amount: values.amount, receivedAt: values.receivedAt, branchId }
    setLastPayment(null)
    return pay.submit({
      studentId,
      body,
      idempotencyKey: idempotency.keyFor({ studentId, ...body }),
    })
  })

  return (
    <section className="panel payment-panel" aria-labelledby="take-payment">
      <h2 id="take-payment">টাকা নাও</h2>
      {/* Hidden once the due moves on (another payment or a reversal), so it never goes stale. */}
      {lastPayment && lastPayment.due === due && (
        <p className="payment-done" role="status">
          Receipt <span className="mono">{lastPayment.receiptNo}</span> issued for{' '}
          <Money amount={lastPayment.payment.amount} />.{' '}
          <Link to={`/receipts/${lastPayment.payment.id}`}>Print receipt</Link>
        </p>
      )}
      {due === 0 ? (
        <p className="hint">Fully paid. Nothing is due.</p>
      ) : (
        <form className="stack-form" noValidate aria-label="Take payment" onSubmit={onSubmit}>
          <p className="current-due">
            Current due: <Money amount={due} />
            {branch && (
              <>
                {' '}
                · receipt from <strong>{branch.name}</strong> ({branch.code})
              </>
            )}
          </p>

          <Field id="payment-amount" label="Amount (৳)" error={errors.amount?.message}>
            <div className="input-with-action">
              <input
                {...fieldA11y('payment-amount', errors.amount?.message)}
                {...form.register('amount')}
                autoComplete="off"
                inputMode="numeric"
                className="input-money"
              />
              <Button
                variant="secondary"
                onClick={() =>
                  form.setValue('amount', String(due), {
                    shouldValidate: form.formState.isSubmitted,
                  })
                }
              >
                Pay full due
              </Button>
            </div>
          </Field>

          <Field
            id="payment-received-at"
            label="Received at (optional)"
            error={errors.receivedAt?.message}
            hint="Leave empty to use the current time. Today or yesterday only, in Dhaka time."
          >
            <input
              {...fieldA11y('payment-received-at', errors.receivedAt?.message)}
              {...form.register('receivedAt')}
              type="datetime-local"
              min={range.min}
              max={range.max}
            />
          </Field>

          {errors.root?.server && (
            <p className="field-error" role="alert">
              {errors.root.server.message}
            </p>
          )}
          <div>
            <Button type="submit" pending={pay.isPending} pendingText="Saving…">
              টাকা নাও
            </Button>
          </div>
        </form>
      )}
    </section>
  )
}
