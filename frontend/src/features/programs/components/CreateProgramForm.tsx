import { zodResolver } from '@hookform/resolvers/zod'
import { useFieldArray, useForm } from 'react-hook-form'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { Field } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { createProgram, programKeys } from '../api'
import { createProgramSchema, MAX_COURSES, type CreateProgramForm as FormValues } from '../schema'
import type { CreateProgramInput, Program } from '../types'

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

  const create = useApiMutation<Program, CreateProgramInput, FormValues>({
    mutationFn: createProgram,
    invalidate: [programKeys.all],
    successMessage: (program) =>
      `Program "${program.name}" added with ${program.courses.length} course${program.courses.length === 1 ? '' : 's'}`,
    onSuccess: () => form.reset(),
    form: { setError: form.setError, fields: FIELDS },
  })

  const coursesError = errors.courses?.root?.message ?? errors.courses?.message

  return (
    <form
      className="stack-form"
      noValidate
      aria-label="Add program"
      onSubmit={form.handleSubmit((values) => create.submit(values))}
    >
      <Field id="program-name" label="Program name" error={errors.name?.message}>
        <input
          {...fieldA11y('program-name', errors.name?.message)}
          {...form.register('name')}
          autoComplete="off"
          placeholder="HSC 2027 Academic Batch"
        />
      </Field>

      <fieldset className="course-rows">
        <legend>Courses</legend>
        {fields.map((row, i) => {
          const nameError = errors.courses?.[i]?.name?.message
          const feeError = errors.courses?.[i]?.fee?.message
          return (
            <div className="course-row" key={row.id}>
              <Field id={`course-${i}-name`} label={`Course ${i + 1} name`} error={nameError}>
                <input
                  {...fieldA11y(`course-${i}-name`, nameError)}
                  {...form.register(`courses.${i}.name`)}
                  autoComplete="off"
                  placeholder="Physics"
                />
              </Field>
              <Field id={`course-${i}-fee`} label={`Course ${i + 1} fee (৳)`} error={feeError}>
                <input
                  {...fieldA11y(`course-${i}-fee`, feeError)}
                  {...form.register(`courses.${i}.fee`)}
                  autoComplete="off"
                  inputMode="numeric"
                  placeholder="5000"
                  className="input-money"
                />
              </Field>
              <Button
                variant="link"
                className="course-remove"
                onClick={() => remove(i)}
                disabled={fields.length === 1}
                aria-label={`Remove course ${i + 1}`}
              >
                Remove
              </Button>
            </div>
          )
        })}
        {coursesError && (
          <p className="field-error" role="alert">
            {coursesError}
          </p>
        )}
        <Button
          variant="secondary"
          onClick={() => append(emptyCourse)}
          disabled={fields.length >= MAX_COURSES}
        >
          + Add course
        </Button>
      </fieldset>

      {errors.root?.server && (
        <p className="field-error" role="alert">
          {errors.root.server.message}
        </p>
      )}
      <div>
        <Button type="submit" pending={create.isPending} pendingText="Saving…">
          Save program
        </Button>
      </div>
    </form>
  )
}
