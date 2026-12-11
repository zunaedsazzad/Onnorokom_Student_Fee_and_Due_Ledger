import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { useApiMutation } from '@/shared/hooks/useApiMutation'
import { Button } from '@/shared/ui/Button'
import { EmptyState, PanelTitle } from '@/shared/ui/feedback'
import { Field } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { QueryState } from '@/shared/ui/QueryState'
import { useT } from '@/shared/i18n/lang'
import { branchKeys, createCashier, useBranches, useCashiers } from '../api'
import { useSelectedBranch } from '../BranchContext'
import type { Cashier } from '../types'

const NAME_MAX = 100

/**
 * The desk branch's cashier list (EX-02). Once a branch has one, every payment and reversal there
 * names the cashier picked in the branch box, and the receipt prints the name.
 */
export function CashierSetup() {
  const { branchId } = useSelectedBranch()
  const branch = useBranches().data?.find((b) => b.id === branchId)
  const t = useT()

  return (
    <section className="panel panel-flush" aria-labelledby="cashiers-heading">
      <div className="panel-head">
        <PanelTitle
          id="cashiers-heading"
          icon="users"
          hint="Pick the cashier in the box at the top right; receipts print the name."
        >
          {branch
            ? t('Cashiers at {branch}', { branch: `${branch.name} (${branch.code})` })
            : t('Cashiers')}
        </PanelTitle>
      </div>
      {branchId ? (
        <CashierBody branchId={branchId} />
      ) : (
        <EmptyState icon="pin">
          Select your branch at the top right to manage its cashiers.
        </EmptyState>
      )}
    </section>
  )
}

const cashierSchema = z.object({
  name: z
    .string()
    .transform((v) => v.trim().replace(/\s+/g, ' '))
    .pipe(
      z
        .string()
        .min(1, 'Name is required.')
        .max(NAME_MAX, `Name can be at most ${NAME_MAX} characters.`),
    ),
})

type CashierForm = z.input<typeof cashierSchema>
const FIELDS = ['name'] as const

function CashierBody({ branchId }: { branchId: string }) {
  const cashiers = useCashiers(branchId)
  const t = useT()
  const form = useForm<CashierForm, unknown, z.output<typeof cashierSchema>>({
    resolver: zodResolver(cashierSchema),
    defaultValues: { name: '' },
  })
  const error = form.formState.errors.name?.message

  const create = useApiMutation<Cashier, { branchId: string; name: string }, CashierForm>({
    mutationFn: createCashier,
    invalidate: [branchKeys.cashiers(branchId)],
    successMessage: (cashier) => t('{name} added as a cashier', { name: cashier.name }),
    onSuccess: () => form.reset(),
    form: { setError: form.setError, fields: FIELDS },
  })

  return (
    <>
      <div className="panel-body">
        <form
          className="inline-form"
          noValidate
          aria-label={t('Add cashier')}
          onSubmit={form.handleSubmit((values) => create.submit({ branchId, name: values.name }))}
        >
          <Field id="cashier-name" label="Cashier name" error={error} style={{ flex: '1 1 220px' }}>
            <input
              {...fieldA11y('cashier-name', error)}
              {...form.register('name')}
              className="input"
              autoComplete="off"
              maxLength={NAME_MAX + 20}
              placeholder={t('Salma Akter')}
            />
          </Field>
          <Button type="submit" pending={create.isPending} pendingText="Saving…">
            {t('Add cashier')}
          </Button>
        </form>
      </div>
      <QueryState query={cashiers} loadingLabel="Loading cashiers…">
        {(list) =>
          list.length === 0 ? (
            <EmptyState
              icon="users"
              detail="Without a list, payments are saved without a cashier name."
            >
              No cashiers yet.
            </EmptyState>
          ) : (
            <ul className="cashier-list">
              {list.map((c) => (
                <li key={c.id}>{c.name}</li>
              ))}
            </ul>
          )
        }
      </QueryState>
    </>
  )
}
