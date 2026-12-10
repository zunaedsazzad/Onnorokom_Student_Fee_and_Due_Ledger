import { zodResolver } from '@hookform/resolvers/zod'
import { useMemo } from 'react'
import { Controller, useForm, useWatch, type FieldErrors } from 'react-hook-form'
import { usePrograms } from '@/features/programs/api'
import type { Program } from '@/features/programs/types'
import { calculateFees, toBasisPoints } from '@/shared/lib/fees'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { EmptyState } from '@/shared/ui/feedback'
import { Field } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { admitStudent, studentKeys } from '../api'
import { admissionSchema, type AdmissionForm as FormValues, type AdmissionValues } from '../schema'
import type { Admission, AdmitStudentInput } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'

const FIELDS = ['name', 'mobile', 'programId', 'courseIds', 'discountPercent'] as const

interface Props {
  branchId: string
  onAdmitted: (admission: Admission) => void
}

/** The ভর্তি form: program, courses with current fees, discount and a live preview (FR-AD-01..07). */
export function AdmissionForm(props: Props) {
  const query = usePrograms()
  return (
    <QueryState query={query} loadingLabel="Loading programs…">
      {(programs) =>
        programs.length === 0 ? (
          <EmptyState>No programs yet. Add one on the Setup page first.</EmptyState>
        ) : (
          <AdmissionFormBody {...props} programs={programs} />
        )
      }
    </QueryState>
  )
}

function AdmissionFormBody({ branchId, onAdmitted, programs }: Props & { programs: Program[] }) {
  const form = useForm<FormValues, unknown, AdmissionValues>({
    resolver: zodResolver(admissionSchema),
    defaultValues: { name: '', mobile: '', programId: '', courseIds: [], discountPercent: '0' },
  })
  const { errors } = form.formState
  const [programId, courseIds, discountPercent] = useWatch({
    control: form.control,
    name: ['programId', 'courseIds', 'discountPercent'],
  })
  const program = programs.find((p) => p.id === programId)

  const admit = useApiMutation<Admission, AdmitStudentInput, FormValues>({
    mutationFn: admitStudent,
    invalidate: [studentKeys.all],
    successMessage: ({ student }) => `${student.name} admitted as ${student.registrationNo}`,
    onSuccess: (admission) => onAdmitted(admission),
    form: { setError: form.setError, fields: FIELDS },
  })

  const coursesError = firstCourseError(errors)

  return (
    <form
      className="stack-form admission-form"
      noValidate
      aria-label="Admit student"
      onSubmit={form.handleSubmit((values) => admit.submit({ ...values, branchId }))}
    >
      <Field id="student-name" label="Student name" error={errors.name?.message}>
        <input
          {...fieldA11y('student-name', errors.name?.message)}
          {...form.register('name')}
          autoComplete="off"
        />
      </Field>

      <Field
        id="student-mobile"
        label="Mobile"
        error={errors.mobile?.message}
        hint="11 digits, e.g. 01712345678. +880 is fine too."
      >
        <input
          {...fieldA11y('student-mobile', errors.mobile?.message)}
          {...form.register('mobile')}
          autoComplete="off"
          inputMode="tel"
          placeholder="01712345678"
        />
      </Field>

      <Field id="student-program" label="Program" error={errors.programId?.message}>
        <select
          {...fieldA11y('student-program', errors.programId?.message)}
          {...form.register('programId', {
            // A new program starts with all its courses ticked; untick what the student skips.
            onChange: (e: { target: { value: string } }) => {
              const picked = programs.find((p) => p.id === e.target.value)
              form.setValue('courseIds', picked?.courses.map((c) => c.id) ?? [])
              form.clearErrors('courseIds')
            },
          })}
        >
          <option value="">Choose a program…</option>
          {programs.map((p) => (
            <option key={p.id} value={p.id}>
              {p.name}
            </option>
          ))}
        </select>
      </Field>

      {program && (
        <Controller
          control={form.control}
          name="courseIds"
          render={({ field }) => (
            <fieldset
              className="course-checks"
              aria-invalid={coursesError ? true : undefined}
              aria-describedby={coursesError ? 'student-courses-error' : undefined}
            >
              <legend>Courses</legend>
              {program.courses.map((course) => {
                const checked = field.value.includes(course.id)
                return (
                  <label key={course.id} className="course-check">
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() =>
                        field.onChange(
                          checked
                            ? field.value.filter((id) => id !== course.id)
                            : [...field.value, course.id],
                        )
                      }
                      onBlur={field.onBlur}
                    />
                    <span>{course.name}</span>
                    <Money amount={course.fee} />
                  </label>
                )
              })}
              {coursesError && (
                <p id="student-courses-error" className="field-error" role="alert">
                  {coursesError}
                </p>
              )}
            </fieldset>
          )}
        />
      )}

      <Field
        id="student-discount"
        label="Discount (%)"
        error={errors.discountPercent?.message}
        hint="0 to 100, up to 2 decimals, on the total fee."
      >
        <input
          {...fieldA11y('student-discount', errors.discountPercent?.message)}
          {...form.register('discountPercent')}
          autoComplete="off"
          inputMode="decimal"
          className="input-money"
        />
      </Field>

      {program && (
        <FeePreview program={program} courseIds={courseIds} discountPercent={discountPercent} />
      )}

      {errors.root?.server && (
        <p className="field-error" role="alert">
          {errors.root.server.message}
        </p>
      )}
      <div>
        <Button type="submit" pending={admit.isPending} pendingText="Saving…">
          Admit student
        </Button>
      </div>
    </form>
  )
}

/** Live preview with the same maths as the server (FR-AD-07); the saved numbers come from the server. */
function FeePreview({
  program,
  courseIds,
  discountPercent,
}: {
  program: Program
  courseIds: string[]
  discountPercent: string
}) {
  const chosen = useMemo(
    () => program.courses.filter((c) => courseIds.includes(c.id)),
    [program, courseIds],
  )

  if (chosen.length === 0) return <p className="hint">Tick at least one course to see the fees.</p>
  if (toBasisPoints(discountPercent) === null)
    return <p className="hint">Enter a valid discount to see the fees.</p>

  const breakdown = calculateFees(
    chosen.map((c) => c.fee),
    discountPercent,
  )
  return (
    <section aria-label="Fee preview" className="fee-preview">
      <FeeBreakdownTable
        caption="Preview (current fees)"
        rows={chosen.map((c, i) => ({ key: c.id, name: c.name, ...breakdown.lines[i]! }))}
        totals={breakdown}
      />
    </section>
  )
}

/** A list-level error, or the first per-course error from the server (`courseIds[1]`). */
function firstCourseError(errors: FieldErrors<FormValues>): string | undefined {
  const courseErrors = errors.courseIds
  if (!courseErrors) return undefined
  if (courseErrors.message) return courseErrors.message
  if (courseErrors.root?.message) return courseErrors.root.message
  if (Array.isArray(courseErrors)) {
    return (courseErrors as ({ message?: string } | undefined)[]).find((e) => e?.message)?.message
  }
  return undefined
}
