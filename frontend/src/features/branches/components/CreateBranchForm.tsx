import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { Field, FieldError } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { branchKeys, createBranch } from '../api'
import { useSelectedBranch } from '../BranchContext'
import { createBranchSchema, NAME_MAX, type CreateBranchForm as FormValues } from '../schema'
import type { Branch, CreateBranchInput } from '../types'
import { useT } from '@/shared/i18n/lang'

const FIELDS = ['name', 'code'] as const

/**
 * Adds a branch (FR-BR-01..03). Success refreshes the branch list, so the top dropdown shows the
 * new branch at once (FR-BR-04); a duplicate name or code is shown next to that field.
 */
export function CreateBranchForm() {
  const { branchId, setBranchId } = useSelectedBranch()
  const form = useForm<FormValues, unknown, CreateBranchInput>({
    resolver: zodResolver(createBranchSchema),
    defaultValues: { name: '', code: '' },
  })
  const { errors } = form.formState
  const t = useT()

  const create = useApiMutation<Branch, CreateBranchInput, FormValues>({
    mutationFn: createBranch,
    invalidate: [branchKeys.all],
    successMessage: (branch) => `Branch ${branch.code} · ${branch.name} added`,
    onSuccess: (branch) => {
      form.reset()
      // The first branch is almost always the one this desk works at.
      if (!branchId) setBranchId(branch.id)
    },
    form: { setError: form.setError, fields: FIELDS },
  })

  return (
    <form
      className="inline-form"
      noValidate
      aria-label={t('Add branch')}
      onSubmit={form.handleSubmit((values) => create.submit(values))}
    >
      <Field
        id="branch-name"
        label="Branch name"
        error={errors.name?.message}
        style={{ flex: '1 1 160px' }}
      >
        <input
          {...fieldA11y('branch-name', errors.name?.message)}
          {...form.register('name')}
          className="input"
          autoComplete="off"
          maxLength={NAME_MAX + 20}
          placeholder={t('Mirpur')}
        />
      </Field>
      <Field
        id="branch-code"
        label="Code"
        error={errors.code?.message}
        hint="3 digits, starts every receipt number"
        style={{ flex: '0 1 150px' }}
      >
        <input
          {...fieldA11y('branch-code', errors.code?.message)}
          {...form.register('code')}
          autoComplete="off"
          inputMode="numeric"
          maxLength={3}
          placeholder="001"
          className="input input-code"
        />
      </Field>
      <Button type="submit" pending={create.isPending} pendingText="Adding…">
        {t('Add branch')}
      </Button>
      {errors.root?.server && (
        <div style={{ flexBasis: '100%' }}>
          <FieldError>{errors.root.server.message}</FieldError>
        </div>
      )}
    </form>
  )
}
