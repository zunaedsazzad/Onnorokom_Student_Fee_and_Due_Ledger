import { zodResolver } from '@hookform/resolvers/zod'
import { useMemo } from 'react'
import { Link } from 'react-router'
import { Controller, useForm, useWatch, type FieldErrors } from 'react-hook-form'
import { usePrograms } from '@/features/programs/api'
import type { Program } from '@/features/programs/types'
import { calculateFees, toBasisPoints } from '@/shared/lib/fees'
import { formatTaka } from '@/shared/lib/money'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { EmptyState, PanelTitle } from '@/shared/ui/feedback'
import { Field, FieldError } from '@/shared/ui/Field'
import { Icon } from '@/shared/ui/Icon'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { admitStudent, studentKeys } from '../api'
import { admissionSchema, type AdmissionForm as FormValues, type AdmissionValues } from '../schema'
import type { Admission, AdmitStudentInput } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'
import { useT } from '@/shared/i18n/lang'
import { useBranches } from '@/features/branches/api'

const FIELDS = ['name', 'mobile', 'programId', 'courseIds', 'discountPercent'] as const

interface Props {
  branchId: string
  onAdmitted: (admission: Admission) => void
}

/** The ভর্তি form: program, courses with current fees, discount and a live preview (FR-AD-01..07). */
export function AdmissionForm(props: Props) {
  const query = usePrograms()
  const t = useT()
  return (
    <QueryState query={query} loadingLabel="Loading programs…">
      {(programs) =>
        programs.length === 0 ? (
          <section className="panel">
            <EmptyState
              icon="book"
              action={
                <Link className="btn btn-secondary" to="/setup">
                  {t('Go to Setup →')}
                </Link>
              }
            >
              No programs yet. Add one on the Setup page first.
            </EmptyState>
          </section>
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
  const t = useT()
  // Shown, not chosen here: the desk's branch decides where the student is admitted (FR-AD-01).
  const branch = useBranches().data?.find((b) => b.id === branchId)

  const admit = useApiMutation<Admission, AdmitStudentInput, FormValues>({
    mutationFn: admitStudent,
    invalidate: [studentKeys.all],
    successMessage: ({ student }) =>
      t('{name} admitted as {reg}', { name: student.name, reg: student.registrationNo }),
    onSuccess: (admission) => onAdmitted(admission),
    form: { setError: form.setError, fields: FIELDS },
  })

  const coursesError = firstCourseError(errors)
  const discountValue = Number(discountPercent)

  return (
    <div className="grid-2">
      <form
        className="panel admission-form"
        noValidate
        aria-label={t('Admit student')}
        onSubmit={form.handleSubmit((values) => admit.submit({ ...values, branchId }))}
      >
        <Field
          id="student-branch"
          label="Admission branch"
          hint="Set by the branch box at the top right. Change it there if this is wrong."
        >
          <div className="locked-field">
            <Icon name="pin" size={16} strokeWidth={2.2} />
            <input
              id="student-branch"
              aria-describedby="student-branch-hint"
              className="input input-locked"
              readOnly
              value={branch ? `${branch.name} (${branch.code})` : ''}
            />
          </div>
        </Field>
        <Field id="student-name" label="Student name" error={errors.name?.message}>
          <input
            {...fieldA11y('student-name', errors.name?.message)}
            {...form.register('name')}
            className="input"
            autoComplete="off"
            placeholder={t('Nusrat Jahan')}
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
            className="input mono"
            style={{ maxWidth: 280 }}
            autoComplete="off"
            inputMode="tel"
            placeholder="01712345678"
          />
        </Field>

        <Field id="student-program" label="Program" error={errors.programId?.message}>
          <span className="select-wrap" style={{ maxWidth: 420 }}>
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
              className="select"
            >
              <option value="">{t('Choose a program…')}</option>
              {programs.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
            <Icon name="chevronDown" size={16} strokeWidth={2.2} />
          </span>
        </Field>

        {program && (
          <Controller
            control={form.control}
            name="courseIds"
            render={({ field }) => (
              <fieldset
                className="fieldset"
                aria-invalid={coursesError ? true : undefined}
                aria-describedby={coursesError ? 'student-courses-error' : undefined}
              >
                <legend>{t('Courses')}</legend>
                <p className="hint" style={{ marginTop: -6, marginBottom: 4 }}>
                  {t('All are ticked. Untick what the student skips.')}{' '}
                  <b style={{ color: 'var(--text)' }}>
                    {t('{n} of {total}', { n: field.value.length, total: program.courses.length })}
                  </b>{' '}
                  {t('chosen.')}
                </p>
                <div className="course-grid">
                  {program.courses.map((course) => {
                    const checked = field.value.includes(course.id)
                    return (
                      <label
                        key={course.id}
                        className={checked ? 'check-row is-on' : 'check-row is-off'}
                      >
                        <input
                          className="checkbox"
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
                        <span className="cr-name">{course.name}</span>
                        <Money amount={course.fee} />
                      </label>
                    )
                  })}
                </div>
                {coursesError && <FieldError id="student-courses-error">{coursesError}</FieldError>}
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
          <div style={{ display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
            <input
              {...fieldA11y('student-discount', errors.discountPercent?.message)}
              {...form.register('discountPercent')}
              className="input input-money"
              style={{ width: 110 }}
              autoComplete="off"
              inputMode="decimal"
            />
            <div className="chips" role="group" aria-label={t('Quick discount')}>
              {DISCOUNT_CHIPS.map((chip) => (
                <button
                  key={chip}
                  type="button"
                  className="chip"
                  aria-pressed={discountPercent.trim() !== '' && discountValue === chip}
                  onClick={() =>
                    form.setValue('discountPercent', String(chip), {
                      shouldValidate: form.formState.isSubmitted,
                    })
                  }
                >
                  {chip}%
                </button>
              ))}
            </div>
          </div>
        </Field>

        {errors.root?.server && <FieldError>{errors.root.server.message}</FieldError>}
        <div className="form-actions">
          <Button
            type="submit"
            className="btn-tall"
            pending={admit.isPending}
            pendingText="Saving…"
          >
            {t('Admit student')}
          </Button>
        </div>
      </form>

      <section className="preview" aria-label={t('Fee preview')}>
        <div className="panel panel-flush">
          <div className="panel-head">
            <PanelTitle icon="receipt">What they will pay</PanelTitle>
          </div>
          {program ? (
            <FeePreview program={program} courseIds={courseIds} discountPercent={discountPercent} />
          ) : (
            <div className="empty" style={{ padding: '28px 20px 32px' }}>
              <strong>{t('Choose a program to see the fees.')}</strong>
            </div>
          )}
        </div>
      </section>
    </div>
  )
}

const DISCOUNT_CHIPS = [0, 10, 25, 50, 100] as const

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
  const t = useT()

  const hint =
    chosen.length === 0
      ? 'Tick at least one course to see the fees.'
      : toBasisPoints(discountPercent) === null
        ? 'Enter a valid discount to see the fees.'
        : null
  if (hint)
    return (
      <div className="panel-body">
        <div className="callout callout-info">
          <Icon name="info" />
          <p>{t(hint)}</p>
        </div>
      </div>
    )

  const breakdown = calculateFees(
    chosen.map((c) => c.fee),
    discountPercent,
  )
  return (
    <>
      <div className="panel-body">
        <div className="headline">
          <span className="hint">{t('Total payable')}</span>
          <b>{formatTaka(breakdown.totalPayable)}</b>
          <span className="hint">
            {t('{fee} fee − {discount} discount ({pct}%)', {
              fee: formatTaka(breakdown.totalFee),
              discount: formatTaka(breakdown.totalDiscount),
              pct: Number(discountPercent),
            })}
          </span>
        </div>
      </div>
      <FeeBreakdownTable
        caption="Preview (current fees)"
        rows={chosen.map((c, i) => ({ key: c.id, name: c.name, ...breakdown.lines[i]! }))}
        totals={breakdown}
        emphasiseTotal
      />
    </>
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
