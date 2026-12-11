import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation } from 'react-router'
import { useBranches } from '@/features/branches/api'
import { reportKeys } from '@/features/reports/api'
import { studentKeys } from '@/features/students/api'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { useIdempotencyKey } from '@/shared/hooks/useIdempotencyKey'
import { Button } from '@/shared/ui/Button'
import { Field, FieldError } from '@/shared/ui/Field'
import { Icon } from '@/shared/ui/Icon'
import { formatTaka } from '@/shared/lib/money'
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
import { useT } from '@/shared/i18n/lang'

const FIELDS = ['amount', 'receivedAt'] as const

interface Props {
  studentId: string
  due: number
  /** For the fully-paid message. */
  totalPayable: number
  /** The branch in the top dropdown: it takes the money and issues the receipt (FR-PY-05). */
  branchId: string
}

/**
 * The টাকা নাও form (FR-SD-04, FR-SD-07). The button locks while the request runs and each payload
 * carries one Idempotency-Key, so a double-click or a retry never charges twice (FR-UI-02).
 */
export function PaymentForm({ studentId, due, totalPayable, branchId }: Props) {
  const schema = useMemo(() => paymentSchema(due), [due])
  const form = useForm<FormValues, unknown, PaymentValues>({
    resolver: zodResolver(schema),
    defaultValues: { amount: '', receivedAt: '' },
  })
  const { errors } = form.formState
  const idempotency = useIdempotencyKey()
  const [lastPayment, setLastPayment] = useState<RecordPaymentResult | null>(null)
  const [backdate, setBackdate] = useState(false)
  const t = useT()
  const branch = useBranches().data?.find((b) => b.id === branchId)
  const range = receivedAtRange()
  const { hash } = useLocation()
  // "Add payment" after an admission links here with #pay: put the cursor straight in the amount.
  const { setFocus } = form
  useEffect(() => {
    if (hash === '#pay' && due > 0) setFocus('amount')
  }, [hash, due, setFocus])

  const pay = useApiMutation<RecordPaymentResult, RecordPaymentVariables, FormValues>({
    mutationFn: recordPayment,
    // The ledger, the student list and any report built on them (FR-SD-06).
    invalidate: [studentKeys.all, reportKeys.all],
    successMessage: (result) => t('Receipt {no} issued', { no: result.receiptNo }),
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
    <>
      {/* Hidden once the due moves on (another payment or a reversal), so it never goes stale. */}
      {lastPayment && lastPayment.due === due && (
        <div className="success-hero" role="status">
          <span className="tick">
            <Icon name="check" size={22} strokeWidth={2.6} />
          </span>
          <p>
            {t('Receipt')} <span className="mono">{lastPayment.receiptNo}</span> {t('issued for')}{' '}
            <Money amount={lastPayment.payment.amount} />.
          </p>
          <Link className="btn btn-primary" to={`/receipts/${lastPayment.payment.id}`}>
            <Icon name="printer" />
            {t('Print receipt')}
          </Link>
        </div>
      )}
      {due === 0 ? (
        <div className="empty paid-state" style={{ padding: '22px 12px', gap: 8 }}>
          <span className="empty-icon">
            <Icon name="check" size={28} strokeWidth={2.6} />
          </span>
          <strong>{t('Fully paid. Nothing is due.')}</strong>
          <span>
            {t('Every taka of {amount} is collected. Nice work.', {
              amount: formatTaka(totalPayable),
            })}
          </span>
        </div>
      ) : (
        <form className="pay-form" noValidate aria-label={t('Take payment')} onSubmit={onSubmit}>
          <p className="due-line">
            {t('Current due:')} <b className="money money-due">{formatTaka(due)}</b>
            {branch && (
              <>
                {' '}
                <span className="muted">·</span>{' '}
                <span>
                  {t('receipt from')}{' '}
                  <span className="branch-tag">
                    {branch.name} ({branch.code})
                  </span>
                </span>
              </>
            )}
          </p>
          <Field id="payment-amount" label="Amount (৳)" error={errors.amount?.message}>
            <div className="input-with-action">
              <input
                {...fieldA11y('payment-amount', errors.amount?.message)}
                {...form.register('amount')}
                className="input input-money input-xl"
                autoComplete="off"
                inputMode="numeric"
                placeholder="0"
                disabled={pay.isPending}
              />
              <Button
                variant="secondary"
                disabled={pay.isPending}
                onClick={() =>
                  form.setValue('amount', String(due), {
                    shouldValidate: form.formState.isSubmitted,
                  })
                }
              >
                {t('Pay full due')}
              </Button>
            </div>
          </Field>
          <details
            className="disclosure"
            open={backdate || Boolean(errors.receivedAt)}
            onToggle={(e) => setBackdate(e.currentTarget.open)}
          >
            <summary>
              <Icon name="chevronRight" size={16} strokeWidth={2.4} />
              {t('Backdate this payment')}
            </summary>
            <Field
              id="payment-received-at"
              label={
                <>
                  {t('Received at')} <span className="label-opt">{t('(optional)')}</span>
                </>
              }
              error={errors.receivedAt?.message}
              hint="Leave empty to use the current time. Today or yesterday only, in Dhaka time."
              style={{ marginTop: 10, maxWidth: 320 }}
            >
              <input
                {...fieldA11y('payment-received-at', errors.receivedAt?.message)}
                {...form.register('receivedAt')}
                className="input"
                type="datetime-local"
                min={range.min}
                max={range.max}
              />
            </Field>
          </details>
          {errors.root?.server && <FieldError>{errors.root.server.message}</FieldError>}
          <Button
            type="submit"
            variant="pay"
            className="btn-block"
            pending={pay.isPending}
            pendingText="Saving…"
          >
            টাকা নাও
          </Button>
        </form>
      )}
    </>
  )
}
