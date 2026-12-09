import { zodResolver } from '@hookform/resolvers/zod'
import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http as mock, HttpResponse } from 'msw'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { http } from '@/shared/api/httpClient'
import { Button } from '@/shared/ui/Button'
import { Field } from '@/shared/ui/Field'
import { fieldA11y } from '@/shared/ui/fieldA11y'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import { useApiMutation } from './useApiMutation'
import { useIdempotencyKey } from './useIdempotencyKey'

const schema = z.object({ amount: z.string().regex(/^[1-9]\d*$/, 'Enter a whole taka amount.') })

/** A minimal "টাকা নাও" form wired exactly the way feature forms will be. */
function PayForm() {
  const form = useForm({ resolver: zodResolver(schema), defaultValues: { amount: '' } })
  const idempotency = useIdempotencyKey()
  const pay = useApiMutation({
    mutationFn: (vars: { amount: number }) =>
      http.post<{ receiptNo: string }>('/pay', vars, idempotency.keyFor(vars)),
    successMessage: (data) => `Receipt ${data.receiptNo} issued`,
    onSuccess: () => idempotency.reset(),
    form: { setError: form.setError, fields: ['amount'] },
  })
  const error = form.formState.errors.amount?.message

  return (
    <form onSubmit={form.handleSubmit((values) => pay.submit({ amount: Number(values.amount) }))}>
      <Field id="amount" label="Amount" error={error}>
        <input {...fieldA11y('amount', error)} {...form.register('amount')} />
      </Field>
      <Button type="submit" pending={pay.isPending} pendingText="Saving…">
        টাকা নাও
      </Button>
    </form>
  )
}

describe('useApiMutation in a form', () => {
  it('sends one request for a fast double-click and toasts the receipt', async () => {
    const keys: (string | null)[] = []
    server.use(
      mock.post(`${API}/pay`, async ({ request }) => {
        keys.push(request.headers.get('Idempotency-Key'))
        await delay(50)
        return HttpResponse.json({ receiptNo: '0010000001' }, { status: 201 })
      }),
    )
    const user = userEvent.setup()
    renderWithProviders(<PayForm />)

    await user.type(screen.getByLabelText('Amount'), '5000')
    await user.dblClick(screen.getByRole('button', { name: 'টাকা নাও' }))

    expect(await screen.findByText('Receipt 0010000001 issued')).toBeInTheDocument()
    expect(keys).toHaveLength(1)
    expect(keys[0]).toMatch(/^[0-9a-f-]{36}$/)
  })

  it('shows server field errors next to the field and the message as a toast', async () => {
    server.use(
      mock.post(`${API}/pay`, () =>
        HttpResponse.json(
          {
            status: 422,
            code: 'AMOUNT_EXCEEDS_DUE',
            detail: 'Amount 8000 is more than the current due of 7300.',
            errors: { amount: ['More than the current due of 7300.'] },
          },
          { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    )
    const user = userEvent.setup()
    renderWithProviders(<PayForm />)

    await user.type(screen.getByLabelText('Amount'), '8000')
    await user.click(screen.getByRole('button', { name: 'টাকা নাও' }))

    expect(await screen.findByText('More than the current due of 7300.')).toBeInTheDocument()
    expect(
      screen.getByText('Amount 8000 is more than the current due of 7300.'),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Amount')).toHaveAttribute('aria-invalid', 'true')
  })

  it('blocks invalid input on the client without calling the server', async () => {
    const user = userEvent.setup()
    renderWithProviders(<PayForm />)

    await user.type(screen.getByLabelText('Amount'), '15.5')
    await user.click(screen.getByRole('button', { name: 'টাকা নাও' }))

    expect(await screen.findByText('Enter a whole taka amount.')).toBeInTheDocument()
  })

  it('reuses the idempotency key when retrying the same amount after a network error', async () => {
    const keys: (string | null)[] = []
    let fail = true
    server.use(
      mock.post(`${API}/pay`, ({ request }) => {
        keys.push(request.headers.get('Idempotency-Key'))
        if (fail) {
          fail = false
          return HttpResponse.error()
        }
        return HttpResponse.json({ receiptNo: '0010000002' }, { status: 201 })
      }),
    )
    const user = userEvent.setup()
    renderWithProviders(<PayForm />)

    await user.type(screen.getByLabelText('Amount'), '5000')
    await user.click(screen.getByRole('button', { name: 'টাকা নাও' }))
    expect(await screen.findByText(/Cannot reach the server/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'টাকা নাও' }))

    await waitFor(() => expect(keys).toHaveLength(2))
    expect(keys[1]).toBe(keys[0])
    expect(await screen.findByText('Receipt 0010000002 issued')).toBeInTheDocument()
  })
})
