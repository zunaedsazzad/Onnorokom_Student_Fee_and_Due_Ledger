import { screen, within } from '@testing-library/react'
import { http as mock, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { StudentDetailPage } from '@/pages/StudentDetailPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { StudentLedger } from './types'

const at = '2026-12-10T12:00:00+06:00'
const ledger = (overrides: Partial<StudentLedger> = {}): StudentLedger => ({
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
    paidAmount: 5000,
    due: 10300,
    admittedAt: at,
    courses: [
      { courseId: 'c-1', name: 'Physics', fee: 6000, discount: 900, payable: 5100 },
      { courseId: 'c-2', name: 'Chemistry', fee: 5000, discount: 750, payable: 4250 },
      { courseId: 'c-3', name: 'Math', fee: 7000, discount: 1050, payable: 5950 },
    ],
  },
  payments: [],
  reversals: [],
  ...overrides,
})

function renderDetails(response: () => Response) {
  server.use(mock.get(`${API}/students/:id`, response))
  return renderWithProviders(
    <Routes>
      <Route path="/students/:studentId" element={<StudentDetailPage />} />
    </Routes>,
    { route: '/students/s-1' },
  )
}

describe('Student details', () => {
  it('shows the balance and the course-wise fee snapshot', async () => {
    renderDetails(() => HttpResponse.json(ledger()))

    expect(await screen.findByRole('heading', { name: 'Rahim Uddin' })).toBeInTheDocument()
    const balance = screen.getByRole('region', { name: 'Balance' })
    expect(balance).toHaveTextContent('Payable৳ 15,300')
    expect(balance).toHaveTextContent('Paid৳ 5,000')
    expect(balance).toHaveTextContent('Due৳ 10,300')

    const physics = screen.getByRole('rowheader', { name: 'Physics' }).closest('tr')!
    expect(physics).toHaveTextContent('৳ 6,000৳ 900৳ 5,100')
    expect(screen.getByText('Fees fixed at admission · discount 15%')).toBeInTheDocument()
    expect(screen.getByText('No payments yet.')).toBeInTheDocument()
    expect(screen.getByText('No reversals.')).toBeInTheDocument()
  })

  it('lists payments with their status and reversals with reason and branch', async () => {
    renderDetails(() =>
      HttpResponse.json(
        ledger({
          payments: [
            {
              id: 'pay-2',
              receiptNo: '0010000002',
              amount: 5000,
              receivedAt: at,
              recordedAt: at,
              branchId: 'b-1',
              branchName: 'Mirpur',
              status: 'Active',
              dueAfter: 10300,
            },
            {
              id: 'pay-1',
              receiptNo: '0010000001',
              amount: 3000,
              receivedAt: at,
              recordedAt: at,
              branchId: 'b-1',
              branchName: 'Mirpur',
              status: 'Reversed',
              dueAfter: 12300,
            },
          ],
          reversals: [
            {
              id: 'rev-1',
              paymentId: 'pay-1',
              receiptNo: '0010000001',
              amount: 3000,
              reason: 'Wrong student',
              reversedAt: at,
              reversingBranchId: 'b-2',
              reversingBranchName: 'Uttara',
              dueAfter: 15300,
            },
          ],
        }),
      ),
    )

    const payments = within(await screen.findByRole('region', { name: 'Payments' })).getAllByRole(
      'row',
    )
    expect(payments[1]).toHaveTextContent('0010000002৳ 5,000')
    expect(payments[1]).toHaveTextContent('Active')
    expect(payments[2]).toHaveTextContent('Reversed')

    const reversals = screen.getByRole('region', { name: 'Reversals' })
    expect(within(reversals).getByText('Wrong student')).toBeInTheDocument()
    expect(within(reversals).getByText('Uttara')).toBeInTheDocument()
    expect(within(reversals).getByText('0010000001')).toBeInTheDocument()
  })

  it('says so when the student does not exist', async () => {
    renderDetails(() =>
      HttpResponse.json(
        { status: 404, code: 'STUDENT_NOT_FOUND', detail: 'Student s-1 was not found.' },
        { status: 404, headers: { 'Content-Type': 'application/problem+json' } },
      ),
    )

    expect(await screen.findByRole('alert')).toHaveTextContent('Student s-1 was not found.')
  })
})
