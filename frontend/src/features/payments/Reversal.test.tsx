import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http as mock, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import type { LedgerPayment, StudentLedger } from '@/features/students/types'
import { StudentDetailPage } from '@/pages/StudentDetailPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { ReversePaymentInput, ReversePaymentResult } from './types'

const at = '2026-12-10T12:00:00+06:00'

const payment = (id: string, receiptNo: string, amount: number): LedgerPayment => ({
  id,
  receiptNo,
  amount,
  receivedAt: at,
  recordedAt: at,
  branchId: 'b-1',
  branchName: 'Mirpur',
  status: 'Active',
  dueAfter: 0,
})

/** Rahim paid 5,000 (receipt …41) and 3,000 (receipt …42) of 15,300. */
function ledgerState(reversedIds: string[] = []): StudentLedger {
  const payments = [payment('pay-42', '0010000042', 3000), payment('pay-41', '0010000041', 5000)]
  const reversed = payments.filter((p) => reversedIds.includes(p.id))
  const paid =
    payments.reduce((sum, p) => sum + p.amount, 0) - reversed.reduce((s, p) => s + p.amount, 0)
  return {
    student: {
      id: 's-1',
      registrationNo: '0012600001',
      name: 'Rahim Uddin',
      mobile: '01712345678',
      programId: 'p-1',
      programName: 'HSC 2027',
      admissionBranchId: 'b-1',
      admissionBranchName: 'Mirpur',
      discountPercent: 15,
      totalFee: 18000,
      totalDiscount: 2700,
      totalPayable: 15300,
      paidAmount: paid,
      due: 15300 - paid,
      admittedAt: at,
      courses: [{ courseId: 'c-1', name: 'Physics', fee: 18000, discount: 2700, payable: 15300 }],
    },
    payments: payments.map((p) =>
      reversedIds.includes(p.id) ? { ...p, status: 'Reversed' as const } : p,
    ),
    reversals: reversed.map((p) => ({
      id: `rev-${p.id}`,
      paymentId: p.id,
      receiptNo: p.receiptNo,
      amount: p.amount,
      reason: 'Wrong student selected',
      reversedAt: at,
      reversingBranchId: 'b-1',
      reversingBranchName: 'Mirpur',
      dueAfter: 0,
    })),
  }
}

interface Posted {
  paymentId: string
  body: ReversePaymentInput
  key: string | null
}

function setup({
  branchId = 'b-1',
  respond,
}: {
  branchId?: string | null
  /** Return nothing to fall through to the normal 201. */
  respond?: (posted: Posted, count: number) => Response | undefined | Promise<Response | undefined>
} = {}) {
  const reversedIds: string[] = []
  const posted: Posted[] = []
  if (branchId) localStorage.setItem('feeledger.selectedBranchId', branchId)
  server.use(
    mock.get(`${API}/branches`, () =>
      HttpResponse.json([{ id: 'b-1', name: 'Mirpur', code: '001', createdAt: at }]),
    ),
    mock.get(`${API}/students/:id`, () => HttpResponse.json(ledgerState(reversedIds))),
    mock.post(`${API}/payments/:paymentId/reversal`, async ({ request, params }) => {
      const entry = {
        paymentId: String(params.paymentId),
        body: (await request.json()) as ReversePaymentInput,
        key: request.headers.get('Idempotency-Key'),
      }
      posted.push(entry)
      const response = await respond?.(entry, posted.length)
      if (response) {
        if (response.status === 409) reversedIds.push(entry.paymentId)
        return response
      }
      reversedIds.push(entry.paymentId)
      const state = ledgerState(reversedIds)
      const reversal = state.reversals.find((r) => r.paymentId === entry.paymentId)!
      return HttpResponse.json<ReversePaymentResult>(
        {
          reversal: {
            ...reversal,
            studentId: 's-1',
            paymentBranchId: 'b-1',
            reason: entry.body.reason,
          },
          due: state.student.due,
        },
        { status: 201 },
      )
    }),
  )
  const user = userEvent.setup()
  renderWithProviders(
    <Routes>
      <Route path="/students/:studentId" element={<StudentDetailPage />} />
    </Routes>,
    { route: '/students/s-1' },
  )
  return { user, posted }
}

const reverseButton = (receiptNo: string) =>
  screen.findByRole('button', { name: `Reverse receipt ${receiptNo}` })
const dialog = () => screen.getByRole('dialog', { name: /Reverse receipt/ })
const paymentsTable = () => screen.getByRole('region', { name: 'Payments' })
const dueCard = () =>
  within(screen.getByRole('region', { name: 'Balance' })).getByText('Due').parentElement!

describe('Reversing a payment', () => {
  it('opens an in-page dialog with the receipt and amount, never a browser alert', async () => {
    const alert = vi.spyOn(window, 'confirm')
    const { user } = setup()

    await user.click(await reverseButton('0010000041'))

    expect(dialog()).toBeInTheDocument()
    expect(within(dialog()).getByRole('heading')).toHaveTextContent('Reverse receipt 0010000041?')
    expect(within(dialog()).getByText(/will no longer count as paid/)).toHaveTextContent(
      'Receipt 0010000041 for ৳ 5,000 will no longer count as paid',
    )
    expect(alert).not.toHaveBeenCalled()
  })

  it('checks the reason as it is typed and sends nothing while it is too short', async () => {
    const { user, posted } = setup()
    await user.click(await reverseButton('0010000041'))
    const reason = within(dialog()).getByLabelText('Reason')

    await user.type(reason, 'oops')
    expect(
      await within(dialog()).findByText('Give a reason of at least 5 characters.'),
    ).toBeInTheDocument()
    expect(reason).toHaveAttribute('aria-invalid', 'true')

    await user.click(within(dialog()).getByRole('button', { name: 'Reverse payment' }))
    await user.type(reason, '!')
    await waitFor(() =>
      expect(
        within(dialog()).queryByText('Give a reason of at least 5 characters.'),
      ).not.toBeInTheDocument(),
    )
    expect(posted).toHaveLength(0)
  })

  it('reverses with a key and the selected branch, then refreshes the ledger', async () => {
    const { user, posted } = setup()
    await user.click(await reverseButton('0010000041'))
    await user.type(within(dialog()).getByLabelText('Reason'), '  Wrong student selected  ')

    await user.click(within(dialog()).getByRole('button', { name: 'Reverse payment' }))

    expect(await screen.findByText('Receipt 0010000041 reversed')).toBeInTheDocument()
    expect(posted).toEqual([
      {
        paymentId: 'pay-41',
        body: { reason: 'Wrong student selected', branchId: 'b-1' },
        key: expect.stringMatching(/\S+/),
      },
    ])
    await waitFor(() => expect(dueCard()).toHaveTextContent('৳ 12,300'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(within(paymentsTable()).getByText('Reversed')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reverse receipt 0010000041' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Reverse receipt 0010000042' })).toBeEnabled()
    expect(
      within(screen.getByRole('region', { name: 'Reversals' })).getByText('Wrong student selected'),
    ).toBeInTheDocument()
  })

  it('locks while saving, so a double-click reverses once', async () => {
    const { user, posted } = setup({
      respond: async () => {
        await delay(50)
        return undefined
      },
    })
    await user.click(await reverseButton('0010000041'))
    await user.type(within(dialog()).getByLabelText('Reason'), 'Duplicate entry')
    const submit = within(dialog()).getByRole('button', { name: 'Reverse payment' })

    await user.dblClick(submit)

    expect(await within(dialog()).findByRole('button', { name: 'Reversing…' })).toBeDisabled()
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(posted).toHaveLength(1)
  })

  it('retries a failed request with the same key', async () => {
    const { user, posted } = setup({
      respond: (_, count) =>
        count === 1
          ? HttpResponse.json(
              { status: 503, code: 'SERVICE_UNAVAILABLE', detail: 'Try again.' },
              { status: 503, headers: { 'Content-Type': 'application/problem+json' } },
            )
          : undefined,
    })
    await user.click(await reverseButton('0010000041'))
    await user.type(within(dialog()).getByLabelText('Reason'), 'Duplicate entry')
    const submit = () => within(dialog()).getByRole('button', { name: 'Reverse payment' })

    await user.click(submit())
    await waitFor(() => expect(submit()).toBeEnabled())
    await user.click(submit())

    await waitFor(() => expect(posted).toHaveLength(2))
    expect(posted[1]!.key).toBe(posted[0]!.key)
  })

  it('closes and shows the fresh ledger when someone else reversed it first', async () => {
    const { user } = setup({
      respond: () =>
        HttpResponse.json(
          {
            status: 409,
            code: 'PAYMENT_ALREADY_REVERSED',
            detail: 'Receipt 0010000041 was already reversed. A payment can be reversed only once.',
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await user.click(await reverseButton('0010000041'))
    await user.type(within(dialog()).getByLabelText('Reason'), 'Duplicate entry')

    await user.click(within(dialog()).getByRole('button', { name: 'Reverse payment' }))

    expect(await screen.findByText(/was already reversed/)).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await waitFor(() =>
      expect(screen.queryByRole('button', { name: 'Reverse receipt 0010000041' })).toBeNull(),
    )
  })

  it('cancel closes the dialog without sending anything', async () => {
    const { user, posted } = setup()
    await user.click(await reverseButton('0010000041'))
    await user.type(within(dialog()).getByLabelText('Reason'), 'Changed my mind')

    await user.click(within(dialog()).getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await user.click(await reverseButton('0010000041'))
    expect(within(dialog()).getByLabelText('Reason')).toHaveValue('')
    expect(posted).toHaveLength(0)
  })

  it('needs a branch before reversing', async () => {
    setup({ branchId: null })

    const button = await reverseButton('0010000041')

    expect(button).toBeDisabled()
    expect(button).toHaveAttribute('title', 'Choose a branch first')
  })
})
