import { zodResolver } from '@hookform/resolvers/zod'
import { useFieldArray, useForm } from 'react-hook-form'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { Field, FieldError } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { createProgram, programKeys } from '../api'
import { createProgramSchema, MAX_COURSES, type CreateProgramForm as FormValues } from '../schema'
import type { CreateProgramInput, Program } from '../types'
import { useT } from '@/shared/i18n/lang'
import { useSearchParams } from 'react-router'
import { PROGRAM_PARAM } from './ProgramList'

const FIELDS = ['name', 'courses'] as const
const emptyCourse = { name: '', fee: '' }

/** A program with all its courses, saved in one request: all or nothing (FR-PG-01/02). */
export function CreateProgramForm() {
  const form = useForm<FormValues, unknown, CreateProgramInput>({
    resolver: zodResolver(createProgramSchema),
    defaultValues: { name: '', courses: [emptyCourse] },
  })
  const { fields, append, remove } = useFieldArray({ control: form.control, name: 'courses' })
  const { errors } = form.formState
  const t = useT()
  const [, setParams] = useSearchParams()

  const create = useApiMutation<Program, CreateProgramInput, FormValues>({
    mutationFn: createProgram,
    invalidate: [programKeys.all],
    successMessage: (program) =>
      t(
        program.courses.length === 1
          ? 'Program "{name}" added with {n} course'
          : 'Program "{name}" added with {n} courses',
        { name: program.name, n: program.courses.length },
      ),
    onSuccess: (program) => {
      form.reset()
      // Open the new program in the list below, ready to check its fees.
      setParams(
        (prev) => {
          const next = new URLSearchParams(prev)
          next.set(PROGRAM_PARAM, program.id)
          return next
        },
        { replace: true },
      )
    },
    form: { setError: form.setError, fields: FIELDS },
  })

  const coursesError = errors.courses?.root?.message ?? errors.courses?.message

  return (
    <form
      className="program-form"
      noValidate
      aria-label={t('Add program')}
      onSubmit={form.handleSubmit((values) => create.submit(values))}
    >
      <h3>{t('Add a program')}</h3>
      <Field id="program-name" label="Program name" error={errors.name?.message}>
        <input
          {...fieldA11y('program-name', errors.name?.message)}
          {...form.register('name')}
          className="input"
          autoComplete="off"
          placeholder={t('HSC 2027 Academic Batch')}
        />
      </Field>

      <fieldset className="fieldset">
        <legend>{t('Courses')}</legend>
        <div className="col-heads" aria-hidden="true">
          <span />
          <span>{t('Name')}</span>
          <span style={{ textAlign: 'right' }}>{t('Fee (৳)')}</span>
          <span style={{ width: 56 }} />
        </div>
        {fields.map((row, i) => {
          const nameError = errors.courses?.[i]?.name?.message
          const feeError = errors.courses?.[i]?.fee?.message
          return (
            <div className="course-line" key={row.id}>
              <span className="course-n">{i + 1}</span>
              <Field
                id={`course-${i}-name`}
                label={t('Course {n} name', { n: i + 1 })}
                hiddenLabel
                error={nameError}
              >
                <input
                  {...fieldA11y(`course-${i}-name`, nameError)}
                  {...form.register(`courses.${i}.name`)}
                  className="input"
                  autoComplete="off"
                  placeholder={t('Physics')}
                />
              </Field>
              <Field
                id={`course-${i}-fee`}
                label={t('Course {n} fee (৳)', { n: i + 1 })}
                hiddenLabel
                error={feeError}
              >
                <input
                  {...fieldA11y(`course-${i}-fee`, feeError)}
                  {...form.register(`courses.${i}.fee`)}
                  className="input input-money"
                  autoComplete="off"
                  inputMode="numeric"
                  placeholder="5000"
                />
              </Field>
              <Button
                variant="link"
                className="danger-link"
                onClick={() => remove(i)}
                disabled={fields.length === 1}
                aria-label={t('Remove course {n}', { n: i + 1 })}
              >
                {t('Remove')}
              </Button>
            </div>
          )
        })}
        {coursesError && <FieldError>{coursesError}</FieldError>}
      </fieldset>

      {errors.root?.server && <FieldError>{errors.root.server.message}</FieldError>}
      <div className="form-split">
        <Button
          variant="secondary"
          onClick={() => append(emptyCourse)}
          disabled={fields.length >= MAX_COURSES}
        >
          {t('+ Add course')}
        </Button>
        <Button type="submit" pending={create.isPending} pendingText="Saving…">
          {t('Save program')}
        </Button>
      </div>
    </form>
  )
}
