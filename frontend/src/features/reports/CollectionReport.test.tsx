import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { Route, Routes, useLocation } from 'react-router'
import { CollectionsPage } from '@/pages/CollectionsPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { CollectionReport } from './types'

const report = (date: string, overrides: Partial<CollectionReport> = {}): CollectionReport => ({
  branchId: 'b-1',
  branchName: 'Mirpur',
  branchCode: '001',
  date,
  summary: {
    paymentCount: 2,
    grossCollected: 8000,
    reversalCount: 1,
    totalReversed: 2000,
    netCash: 6000,
  },
  payments: [
    {
      paymentId: 'pay-41',
      receiptNo: '0010000041',
      studentId: 's-1',
      studentName: 'Rahim Uddin',
      registrationNo: '0012600001',
      amount: 5000,
      receivedAt: `${date}T09:30:00+06:00`,
    },
    {
      paymentId: 'pay-42',
      receiptNo: '0010000042',
      studentId: 's-2',
      studentName: 'Karim Ahmed',
      registrationNo: '0012600002',
      amount: 3000,
      receivedAt: `${date}T10:30:00+06:00`,
    },
  ],
  reversals: [
    {
      reversalId: 'rev-1',
      paymentId: 'pay-07',
      receiptNo: '0010000007',
      studentId: 's-3',
      studentName: 'Nadia Islam',
      registrationNo: '0012600003',
      amount: 2000,
      reason: 'Wrong student selected',
      reversedAt: `${date}T11:30:00+06:00`,
      paymentReceivedAt: '2026-12-09T16:00:00+06:00',
      reversingBranchName: 'Uttara',
    },
  ],
  ...overrides,
})

function Location() {
  const location = useLocation()
  return <output data-testid="location">{location.pathname + location.search}</output>
}

function setup({ route = '/collections', branchId = 'b-1' as string | null } = {}) {
  const requests: URL[] = []
  if (branchId) localStorage.setItem('feeledger.selectedBranchId', branchId)
  server.use(
    mock.get(`${API}/branches`, () =>
      HttpResponse.json([
        { id: 'b-1', name: 'Mirpur', code: '001', createdAt: '2026-12-01T00:00:00Z' },
      ]),
    ),
    mock.get(`${API}/branches/:id/collections`, ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      return HttpResponse.json(report(url.searchParams.get('date')!))
    }),
  )
  const user = userEvent.setup()
  renderWithProviders(
    <Routes>
      <Route
        path="/collections"
        element={
          <>
            <CollectionsPage />
            <Location />
          </>
        }
      />
    </Routes>,
    { route },
  )
  return { user, requests }
}

describe('Daily collection report', () => {
  beforeEach(() => {
    // 10 Dec 2026, 19:00 UTC is already 11 Dec in Dhaka (FR-CL-06).
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-10T19:00:00Z') })
  })
  afterEach(() => vi.useRealTimers())

  it('defaults to the selected branch and today in Dhaka', async () => {
    const { requests } = setup()

    expect(await screen.findByText('Mirpur (001)')).toBeInTheDocument()
    expect(screen.getByText(/Friday, 11 December 2026/)).toBeInTheDocument()
    expect(screen.getByLabelText('Date (Dhaka)')).toHaveValue('2026-12-11')
    expect(requests.map((r) => r.pathname + r.search)).toEqual([
      '/branches/b-1/collections?date=2026-12-11',
    ])
  })

  it('shows the summary, payments and reversals', async () => {
    setup()

    const summary = await screen.findByRole('region', { name: 'Summary' })
    expect(summary).toHaveTextContent('Payments2')
    expect(summary).toHaveTextContent('Gross collected৳ 8,000')
    expect(summary).toHaveTextContent('Reversed (1)৳ 2,000')
    expect(summary).toHaveTextContent('Net cash৳ 6,000')

    const payments = screen.getByRole('region', { name: 'Payments' })
    // Header, two payments and the totals row.
    expect(within(payments).getAllByRole('row')).toHaveLength(4)
    expect(within(payments).getByRole('link', { name: '0010000041' })).toHaveAttribute(
      'href',
      '/receipts/pay-41',
    )
    const reversals = screen.getByRole('region', { name: 'Reversals' })
    const row = within(reversals).getByText('Wrong student selected').closest('tr')!
    expect(row).toHaveTextContent('0010000007')
    expect(row).toHaveTextContent('−৳ 2,000')
    expect(row).toHaveTextContent('Uttara')
    expect(row).toHaveTextContent('09 Dec 2026')
  })

  it('keeps the chosen date in the URL and loads that day', async () => {
    const { requests } = setup()
    await screen.findByText('Mirpur (001)')

    fireEvent.change(screen.getByLabelText('Date (Dhaka)'), { target: { value: '2026-12-09' } })

    expect(await screen.findByText(/Wednesday, 9 December 2026/)).toBeInTheDocument()
    expect(screen.getByTestId('location')).toHaveTextContent('/collections?date=2026-12-09')
    expect(requests.at(-1)!.searchParams.get('date')).toBe('2026-12-09')
  })

  it('opens a dated report from a shared link', async () => {
    setup({ route: '/collections?date=2026-12-01' })
    expect(await screen.findByText(/Tuesday, 1 December 2026/)).toBeInTheDocument()
  })

  it('falls back to today for a malformed date in the URL', async () => {
    const { requests } = setup({ route: '/collections?date=yesterday' })
    await screen.findByText('Mirpur (001)')
    expect(requests.at(-1)!.searchParams.get('date')).toBe('2026-12-11')
  })

  it('offers a CSV download and a print view', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => {})
    const { user } = setup()
    await screen.findByText('Mirpur (001)')

    expect(screen.getByRole('link', { name: 'Download CSV' })).toHaveAttribute(
      'href',
      `${API}/branches/b-1/collections?date=2026-12-11&format=csv`,
    )
    await user.click(screen.getByRole('button', { name: 'Print' }))
    expect(print).toHaveBeenCalledOnce()
  })

  it('says so when nothing happened that day', async () => {
    setup()
    server.use(
      mock.get(`${API}/branches/:id/collections`, () =>
        HttpResponse.json(
          report('2026-12-11', {
            summary: {
              paymentCount: 0,
              grossCollected: 0,
              reversalCount: 0,
              totalReversed: 0,
              netCash: 0,
            },
            payments: [],
            reversals: [],
          }),
        ),
      ),
    )

    expect(await screen.findByText('No payments on this day.')).toBeInTheDocument()
    expect(screen.getByText('No reversals on this day.')).toBeInTheDocument()
  })

  it('asks for a branch first', async () => {
    const { requests } = setup({ branchId: null })

    await waitFor(() => expect(screen.queryByLabelText('Date (Dhaka)')).not.toBeInTheDocument())
    expect(requests).toHaveLength(0)
  })
})
