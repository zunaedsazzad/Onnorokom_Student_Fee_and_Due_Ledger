import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useId } from 'react'
import { useForm } from 'react-hook-form'
import type { LedgerPayment } from '@/features/students/types'
import { reportKeys } from '@/features/reports/api'
import { studentKeys } from '@/features/students/api'
import { ApiError } from '@/shared/api/ApiError'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { useIdempotencyKey } from '@/shared/hooks/useIdempotencyKey'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { Field, FieldError } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { Money } from '@/shared/ui/Money'
import { reversePayment, type ReversePaymentVariables } from '../api'
import { REASON_MAX, REASON_MIN, reversalSchema, type ReversalForm } from '../schema'
import type { ReversePaymentResult } from '../types'
import { useT } from '@/shared/i18n/lang'
import { useDeskCashier } from '@/features/branches/deskCashier'

const FIELDS = ['reason'] as const

interface Props {
  /** The payment to reverse; null keeps the dialog closed. */
  payment: LedgerPayment | null
  /** The branch in the top dropdown, stored on the reversal for audit. */
  branchId: string
  onClose: () => void
}

/**
 * The in-page confirm step for reversing a payment (FR-RV-05): it shows the receipt and amount and
 * asks for a reason, validated as the cashier types. Submit locks and carries one Idempotency-Key.
 */
export function ReverseDialog({ payment, branchId, onClose }: Props) {
  const formId = useId()
  const t = useT()
  const desk = useDeskCashier(branchId)
  const queryClient = useQueryClient()
  const idempotency = useIdempotencyKey()
  const form = useForm<ReversalForm>({
    resolver: zodResolver(reversalSchema),
    mode: 'onChange',
    defaultValues: { reason: '' },
  })
  const { errors } = form.formState

  const close = () => {
    form.reset()
    idempotency.reset()
    onClose()
  }

  const reverse = useApiMutation<ReversePaymentResult, ReversePaymentVariables, ReversalForm>({
    mutationFn: async (variables) => {
      try {
        return await reversePayment(variables)
      } catch (error) {
        // Someone else reversed it first: show the fresh ledger instead of leaving a stale button.
        if (error instanceof ApiError && error.status === 409) {
          void queryClient.invalidateQueries({ queryKey: studentKeys.all })
          void queryClient.invalidateQueries({ queryKey: reportKeys.all })
          close()
        }
        throw error
      }
    },
    invalidate: [studentKeys.all, reportKeys.all],
    successMessage: (result) => t('Receipt {no} reversed', { no: result.reversal.receiptNo }),
    onSuccess: close,
    form: { setError: form.setError, fields: FIELDS },
  })

  const onSubmit = form.handleSubmit((values) => {
    if (!payment || desk.missing) return
    const body = {
      reason: values.reason.trim(),
      branchId,
      ...(desk.cashierId && { cashierId: desk.cashierId }),
    }
    return reverse.submit({
      paymentId: payment.id,
      body,
      idempotencyKey: idempotency.keyFor({ paymentId: payment.id, ...body }),
    })
  })

  return (
    <Dialog
      open={payment !== null}
      icon="undo"
      title={
        payment ? (
          <>
            {t('Reverse receipt')} <span className="mono">{payment.receiptNo}</span>?
          </>
        ) : (
          ''
        )
      }
      onClose={() => {
        if (!reverse.isPending) close()
      }}
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={reverse.isPending}>
            {t('Cancel')}
          </Button>
          <Button
            type="submit"
            form={formId}
            variant="danger"
            pending={reverse.isPending}
            pendingText="Reversing…"
            disabled={desk.missing}
          >
            {t('Reverse payment')}
          </Button>
        </>
      }
    >
      {payment && (
        <form
          id={formId}
          noValidate
          aria-label={t('Reverse payment')}
          onSubmit={onSubmit}
          style={{ display: 'flex', flexDirection: 'column', gap: 16 }}
        >
          {desk.missing && (
            <p className="callout callout-warn" role="alert">
              {t('Choose the cashier at the top right before reversing.')}
            </p>
          )}
          <p>
            {t('Receipt')} <span className="mono">{payment.receiptNo}</span> {t('for')}{' '}
            <b>
              <Money amount={payment.amount} />
            </b>{' '}
            {t(
              'will no longer count as paid, so the due goes up by that amount. The receipt number is never reused.',
            )}
          </p>
          <Field
            id="reverse-reason"
            label="Reason"
            error={errors.reason?.message}
            hint={t('At least {n} characters.', { n: REASON_MIN })}
          >
            <textarea
              {...fieldA11y('reverse-reason', errors.reason?.message)}
              {...form.register('reason')}
              className="textarea"
              rows={3}
              maxLength={REASON_MAX}
              disabled={reverse.isPending}
              autoFocus
            />
          </Field>
          {errors.root?.server && <FieldError>{errors.root.server.message}</FieldError>}
        </form>
      )}
    </Dialog>
  )
}
