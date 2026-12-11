import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { FieldError } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { formatTaka } from '@/shared/lib/money'
import { changeCourseFee, programKeys } from '../api'
import { changeFeeSchema, type ChangeFeeForm as FormValues } from '../schema'
import type { Course } from '../types'
import { useT } from '@/shared/i18n/lang'

/**
 * Inline "Change fee" for one course (FR-PG-04). The new fee applies to future admissions only;
 * admitted students keep their snapshot (FR-PG-06).
 */
export function ChangeFeeForm({ course, onDone }: { course: Course; onDone: () => void }) {
  const form = useForm<FormValues, unknown, { fee: number }>({
    resolver: zodResolver(changeFeeSchema),
    defaultValues: { fee: String(course.fee) },
  })
  const error = form.formState.errors.fee?.message ?? form.formState.errors.root?.server?.message
  const id = `fee-${course.id}`
  const t = useT()

  const change = useApiMutation<Course, { courseId: string; fee: number }, FormValues>({
    mutationFn: changeCourseFee,
    invalidate: [programKeys.all, programKeys.feeHistory(course.id)],
    successMessage: (updated) =>
      updated.fee === course.fee
        ? t('{course}: fee unchanged', { course: course.name })
        : t('{course}: fee changed from {from} to {to}', {
            course: course.name,
            from: formatTaka(course.fee),
            to: formatTaka(updated.fee),
          }),
    onSuccess: onDone,
    form: { setError: form.setError, fields: ['fee'] },
  })

  return (
    <form
      className="fee-edit"
      noValidate
      aria-label={t('Change fee for {course}', { course: course.name })}
      onSubmit={form.handleSubmit(({ fee }) => change.submit({ courseId: course.id, fee }))}
    >
      <label htmlFor={id} className="sr-only">
        {t('New fee for {course}', { course: course.name })}
      </label>
      <input
        {...fieldA11y(id, error)}
        {...form.register('fee')}
        className="input input-money"
        inputMode="numeric"
        autoComplete="off"
        // The cashier just clicked "Change fee": the cursor belongs in the new fee.
        // oxlint-disable-next-line jsx-a11y/no-autofocus
        autoFocus
      />
      <Button type="submit" size="small" pending={change.isPending} pendingText="Saving…">
        {t('Save')}
      </Button>
      <Button variant="link" onClick={onDone}>
        {t('Cancel')}
      </Button>
      {error && <FieldError id={`${id}-error`}>{error}</FieldError>}
    </form>
  )
}
