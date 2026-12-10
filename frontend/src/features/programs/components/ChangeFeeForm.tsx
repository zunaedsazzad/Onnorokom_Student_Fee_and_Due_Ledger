import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { formatTaka } from '@/shared/lib/money'
import { changeCourseFee, programKeys } from '../api'
import { changeFeeSchema, type ChangeFeeForm as FormValues } from '../schema'
import type { Course } from '../types'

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

  const change = useApiMutation<Course, { courseId: string; fee: number }, FormValues>({
    mutationFn: changeCourseFee,
    invalidate: [programKeys.all, programKeys.feeHistory(course.id)],
    successMessage: (updated) =>
      updated.fee === course.fee
        ? `${course.name}: fee unchanged`
        : `${course.name}: fee changed from ${formatTaka(course.fee)} to ${formatTaka(updated.fee)}`,
    onSuccess: onDone,
    form: { setError: form.setError, fields: ['fee'] },
  })

  return (
    <form
      className="inline-edit"
      noValidate
      aria-label={`Change fee for ${course.name}`}
      onSubmit={form.handleSubmit(({ fee }) => change.submit({ courseId: course.id, fee }))}
    >
      <label htmlFor={id} className="visually-hidden">
        New fee for {course.name}
      </label>
      <input
        {...fieldA11y(id, error)}
        {...form.register('fee')}
        inputMode="numeric"
        autoComplete="off"
        className="input-money"
        autoFocus
      />
      <Button type="submit" pending={change.isPending} pendingText="Saving…">
        Save
      </Button>
      <Button variant="link" onClick={onDone}>
        Cancel
      </Button>
      {error && (
        <p id={`${id}-error`} className="field-error" role="alert">
          {error}
        </p>
      )}
    </form>
  )
}
