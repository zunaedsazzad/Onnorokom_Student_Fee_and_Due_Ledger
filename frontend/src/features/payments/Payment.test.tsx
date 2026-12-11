import { CashierSelector } from '@/features/branches/CashierSelector'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http as mock, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import type { LedgerPayment, StudentLedger } from '@/features/students/types'
import { StudentDetailPage } from '@/pages/StudentDetailPage'
import { dhakaDate } from '@/shared/lib/time'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { RecordPaymentInput, RecordPaymentResult } from './types'

const at = '2026-12-10T12:00:00+06:00'
const DAY_MS = 24 * 60 * 60 * 1000

/** Rahim owes 10,300 of 15,300 until a payment is posted. */
function ledgerState(paid = 5000, payments: LedgerPayment[] = []): StudentLedger {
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
    payments,
    reversals: [],
  }
}

interface Posted {
  body: RecordPaymentInput
  key: string | null
}

/**
 * Mocks the ledger, the branch list and the payment endpoint. A successful payment changes what
 * the next ledger read returns, like the real server.
 */
function setup({
  paid = 5000,
  branchId = 'b-1',
  respond,
}: {
  paid?: number
  /** The branch picked in the top dropdown; null means none yet. */
  branchId?: string | null
  respond?: (posted: Posted, count: number) => Response | Promise<Response>
} = {}) {
  let state = ledgerState(paid)
  const posted: Posted[] = []
  if (branchId) localStorage.setItem('feeledger.selectedBranchId', branchId)
  server.use(
    mock.get(`${API}/branches`, () =>
      HttpResponse.json([{ id: 'b-1', name: 'Mirpur', code: '001', createdAt: at }]),
    ),
    mock.get(`${API}/students/:id`, () => HttpResponse.json(state)),
    mock.post(`${API}/students/:id/payments`, async ({ request }) => {
      const entry = {
        body: (await request.json()) as RecordPaymentInput,
        key: request.headers.get('Idempotency-Key'),
      }
      posted.push(entry)
      if (respond) return respond(entry, posted.length)
      const due = state.student.due - entry.body.amount
      const payment = {
        id: 'pay-42',
        studentId: 's-1',
        branchId: 'b-1',
        branchName: 'Mirpur',
        receiptNo: '0010000042',
        amount: entry.body.amount,
        receivedAt: entry.body.receivedAt ?? at,
        recordedAt: at,
        dueAfter: due,
      }
      state = ledgerState(state.student.paidAmount + entry.body.amount, [
        { ...payment, status: 'Active' },
      ])
      return HttpResponse.json<RecordPaymentResult>(
        { payment, receiptNo: payment.receiptNo, due },
        { status: 201 },
      )
    }),
    mock.post(`${API}/payments/:id/reversal`, () => {
      const reversed = state.payments[0]!
      state = ledgerState(state.student.paidAmount - reversed.amount, [
        { ...reversed, status: 'Reversed' },
      ])
      return HttpResponse.json(
        {
          reversal: { receiptNo: reversed.receiptNo, amount: reversed.amount },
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

const amountInput = () => screen.getByLabelText('Amount (৳)')
const payButton = () => screen.getByRole('button', { name: 'টাকা নাও' })

describe('Taking a payment', () => {
  it('drops the "Receipt issued" line once that payment is reversed', async () => {
    const { user } = setup()
    await screen.findByRole('form', { name: 'Take payment' })
    await user.type(amountInput(), '5000')
    await user.click(payButton())
    expect(await screen.findByText(/issued for/)).toBeInTheDocument()

    await user.click(await screen.findByRole('button', { name: 'Reverse receipt 0010000042' }))
    await user.type(screen.getByLabelText('Reason'), 'Wrong student selected')
    await user.click(screen.getByRole('button', { name: 'Reverse payment' }))

    expect(await screen.findByText('Receipt 0010000042 reversed')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText(/issued for/)).not.toBeInTheDocument())
  })

  it('posts the amount with an idempotency key and refreshes the ledger without a reload', async () => {
    const { user, posted } = setup()
    const form = await screen.findByRole('form', { name: 'Take payment' })
    expect(await within(form).findByText(/Current due/)).toHaveTextContent(
      'Current due: ৳ 10,300 · receipt from Mirpur (001)',
    )

    await user.type(amountInput(), '5,000')
    await user.click(payButton())

    expect(await screen.findByText('Receipt 0010000042 issued')).toBeInTheDocument()
    expect(posted).toEqual([
      { body: { amount: 5000, receivedAt: null, branchId: 'b-1' }, key: expect.any(String) },
    ])
    expect(screen.getByText(/issued for/)).toHaveTextContent(
      'Receipt 0010000042 issued for ৳ 5,000.',
    )
    expect(screen.getByRole('link', { name: 'Print receipt' })).toHaveAttribute(
      'href',
      '/receipts/pay-42',
    )
    await waitFor(() =>
      expect(screen.getByRole('region', { name: 'Balance' })).toHaveTextContent('Due৳ 5,300'),
    )
    const rows = within(screen.getByRole('region', { name: 'Payments' })).getAllByRole('row')
    expect(rows[1]).toHaveTextContent('0010000042৳ 5,000')
    expect(within(rows[1]!).getByRole('link', { name: '0010000042' })).toHaveAttribute(
      'href',
      '/receipts/pay-42',
    )
    expect(amountInput()).toHaveValue('')
  })

  it('fills the whole due with "Pay full due"', async () => {
    const { user, posted } = setup()

    await user.click(await screen.findByRole('button', { name: 'Pay full due' }))
    expect(amountInput()).toHaveValue('10300')
    await user.click(payButton())

    await screen.findByText('Receipt 0010000042 issued')
    expect(posted[0]?.body.amount).toBe(10300)
  })

  it('sends one payment for a fast double-click', async () => {
    const { user, posted } = setup({
      respond: async () => {
        await delay(50)
        return HttpResponse.json(
          { status: 500, code: 'INTERNAL_ERROR', detail: 'Something went wrong on the server.' },
          { status: 500, headers: { 'Content-Type': 'application/problem+json' } },
        )
      },
    })

    await user.type(await screen.findByLabelText('Amount (৳)'), '1000')
    await user.dblClick(payButton())

    expect(await screen.findByText('Something went wrong on the server.')).toBeInTheDocument()
    expect(posted).toHaveLength(1)
  })

  it('reuses the key when retrying the same payment and uses a new one for the next', async () => {
    const { user, posted } = setup({
      respond: (_, count) =>
        count === 1
          ? HttpResponse.error()
          : HttpResponse.json<RecordPaymentResult>(
              {
                payment: {
                  id: `pay-${count}`,
                  studentId: 's-1',
                  branchId: 'b-1',
                  branchName: 'Mirpur',
                  receiptNo: `001000000${count}`,
                  amount: 1000,
                  receivedAt: at,
                  recordedAt: at,
                  dueAfter: 9300,
                },
                receiptNo: `001000000${count}`,
                due: 9300,
              },
              { status: 201 },
            ),
    })

    await user.type(await screen.findByLabelText('Amount (৳)'), '1000')
    await user.click(payButton())
    expect(
      await screen.findByText('Cannot reach the server. Check your connection and try again.'),
    ).toBeInTheDocument()
    expect(amountInput()).toHaveValue('1000')

    await user.click(payButton())
    await screen.findByText('Receipt 0010000002 issued')
    await user.type(amountInput(), '1000')
    await user.click(payButton())
    await screen.findByText('Receipt 0010000003 issued')

    expect(posted.map((p) => p.key)).toEqual([posted[0]!.key, posted[0]!.key, expect.any(String)])
    expect(posted[2]!.key).not.toBe(posted[0]!.key)
  })

  it.each([
    ['1500.50', 'Amount must be a whole number of taka.'],
    ['0', 'Amount must be more than 0.'],
    ['abc', 'Amount must be a number.'],
    ['20000', 'Amount 20000 is more than the current due of 10300.'],
  ])('refuses %s before calling the server', async (typed, message) => {
    const { user, posted } = setup()

    await user.type(await screen.findByLabelText('Amount (৳)'), typed)
    await user.click(payButton())

    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(amountInput()).toHaveAccessibleDescription(message)
    expect(posted).toHaveLength(0)
  })

  it('sends the received time as Dhaka time and refuses a future one', async () => {
    const { user, posted } = setup()
    const today = dhakaDate()
    const tomorrow = dhakaDate(new Date(Date.now() + DAY_MS))
    const receivedAt = await screen.findByLabelText('Received at (optional)')

    await user.type(amountInput(), '500')
    fireEvent.change(receivedAt, { target: { value: `${tomorrow}T00:00` } })
    await user.click(payButton())
    expect(await screen.findByText('Received time cannot be in the future.')).toBeInTheDocument()
    expect(posted).toHaveLength(0)

    fireEvent.change(receivedAt, { target: { value: `${today}T00:00` } })
    await user.click(payButton())

    await screen.findByText('Receipt 0010000042 issued')
    expect(posted[0]?.body.receivedAt).toBe(`${today}T00:00:00+06:00`)
  })

  it('shows the server’s over-due message next to the amount', async () => {
    const detail = 'Amount 9000 is more than the current due of 7300.'
    const { user } = setup({
      respond: () =>
        HttpResponse.json(
          { status: 422, code: 'AMOUNT_EXCEEDS_DUE', detail, errors: { amount: [detail] } },
          { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })

    await user.type(await screen.findByLabelText('Amount (৳)'), '9000')
    await user.click(payButton())

    await waitFor(() => expect(amountInput()).toHaveAccessibleDescription(detail))
    expect(payButton()).toBeEnabled()
  })

  it('says when nothing is due', async () => {
    setup({ paid: 15300 })

    expect(await screen.findByText('Fully paid. Nothing is due.')).toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Take payment' })).not.toBeInTheDocument()
  })

  it('asks for a branch before taking money', async () => {
    setup({ branchId: null })

    expect(await screen.findByText('Select your branch first.')).toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Take payment' })).not.toBeInTheDocument()
  })
})

describe('Payment method and cashier (EX-02, EX-03)', () => {
  it('sends a bKash payment with its transaction id, normalised', async () => {
    const { user, posted } = setup()
    await screen.findByRole('form', { name: 'Take payment' })

    await user.type(amountInput(), '2000')
    await user.selectOptions(screen.getByLabelText('Paid by'), 'bKash')
    await user.click(payButton())
    expect(
      await screen.findByText('Transaction id is required for this payment method.'),
    ).toBeInTheDocument()
    expect(posted).toEqual([])

    await user.type(screen.getByLabelText('Transaction id'), ' 8n7a 6d5x ')
    await user.click(payButton())

    await screen.findByText('Receipt 0010000042 issued')
    expect(posted[0]?.body).toEqual({
      amount: 2000,
      receivedAt: null,
      branchId: 'b-1',
      method: 'bKash',
      transactionId: '8N7A6D5X',
    })
  })

  it('waits for a cashier when the branch has a list, then names them on the payment', async () => {
    server.use(
      mock.get(`${API}/branches/:id/cashiers`, () =>
        HttpResponse.json([{ id: 'c-1', branchId: 'b-1', name: 'Salma Akter', createdAt: at }]),
      ),
    )
    const { user, posted } = setup()
    renderWithProviders(<CashierSelector />)

    expect(
      await screen.findByText('Choose the cashier at the top right before taking money.'),
    ).toBeInTheDocument()
    expect(payButton()).toBeDisabled()

    await user.selectOptions(screen.getByLabelText('Cashier'), 'Salma Akter')
    expect(await screen.findByText('Salma Akter', { selector: 'b' })).toBeInTheDocument()
    await user.type(amountInput(), '1000')
    await user.click(payButton())

    await screen.findByText('Receipt 0010000042 issued')
    expect(posted[0]?.body).toEqual({
      amount: 1000,
      receivedAt: null,
      branchId: 'b-1',
      cashierId: 'c-1',
    })
  })
})
