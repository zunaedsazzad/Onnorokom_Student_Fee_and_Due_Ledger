import { fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { Route, Routes, useLocation } from 'react-router'
import { DueReportPage } from '@/pages/DueReportPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { DueReport } from './types'

const report = (asOf?: string): DueReport => ({
  branchId: 'b-1',
  branchName: 'Mirpur',
  branchCode: '001',
  asOf,
  programs: [
    {
      programId: 'p-hsc',
      name: 'HSC 2027',
      students: 3,
      payable: 45900,
      paid: asOf ? 8000 : 7000,
      due: asOf ? 37900 : 38900,
      studentsWithDue: 3,
    },
    {
      programId: 'p-ssc',
      name: 'SSC 2027',
      students: 1,
      payable: 15300,
      paid: 15300,
      due: 0,
      studentsWithDue: 0,
    },
  ],
  totals: {
    students: 4,
    payable: 61200,
    paid: asOf ? 23300 : 22300,
    due: asOf ? 37900 : 38900,
    studentsWithDue: 3,
  },
})

function Location() {
  const location = useLocation()
  return <output data-testid="location">{location.pathname + location.search}</output>
}

function setup({ route = '/due-report', branchId = 'b-1' as string | null } = {}) {
  const requests: URL[] = []
  if (branchId) localStorage.setItem('feeledger.selectedBranchId', branchId)
  server.use(
    mock.get(`${API}/branches`, () =>
      HttpResponse.json([
        { id: 'b-1', name: 'Mirpur', code: '001', createdAt: '2026-12-01T00:00:00Z' },
      ]),
    ),
    mock.get(`${API}/branches/:id/due-report`, ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      return HttpResponse.json(report(url.searchParams.get('asOf') ?? undefined))
    }),
  )
  const user = userEvent.setup()
  renderWithProviders(
    <>
      <Routes>
        <Route path="/due-report" element={<DueReportPage />} />
        <Route path="/students" element={<p>Student list</p>} />
      </Routes>
      <Location />
    </>,
    { route },
  )
  return { user, requests }
}

describe('Branch due report', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-11T06:00:00Z') })
  })
  afterEach(() => vi.useRealTimers())

  it('shows the current position by program with totals', async () => {
    const { requests } = setup()

    expect(await screen.findByText(/· now ·/)).toHaveTextContent('Mirpur (001)')
    const totals = screen.getByRole('region', { name: 'Totals' })
    expect(totals).toHaveTextContent('Students4')
    expect(totals).toHaveTextContent('Payable৳ 61,200')
    expect(totals).toHaveTextContent('Paid৳ 22,300')
    expect(totals).toHaveTextContent('Due (3 students)৳ 38,900')
    const hsc = screen.getByText('HSC 2027').closest('tr')!
    expect(hsc).toHaveTextContent('HSC 202715% collected3৳ 45,900৳ 7,000৳ 38,9003View students')
    expect(requests.map((r) => r.search)).toEqual([''])
  })

  it('shows the position as of a chosen day, kept in the URL', async () => {
    const { user, requests } = setup()
    await screen.findByText(/· now ·/)

    fireEvent.change(screen.getByLabelText('As of the end of (Dhaka)'), {
      target: { value: '2026-12-10' },
    })

    expect(await screen.findByText(/as of the end of 2026-12-10/)).toBeInTheDocument()
    expect(screen.getByTestId('location')).toHaveTextContent('/due-report?asOf=2026-12-10')
    expect(requests.at(-1)!.searchParams.get('asOf')).toBe('2026-12-10')
    expect(screen.getByText(/the list shows their due today/)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Show current' }))
    expect(await screen.findByText(/· now ·/)).toBeInTheDocument()
    expect(screen.getByTestId('location')).toHaveTextContent(/^\/due-report$/)
  })

  it('opens the student list filtered to branch, program and due > 0 on a row click', async () => {
    const { user } = setup()

    await user.click((await screen.findByText('HSC 2027')).closest('tr')!)

    expect(await screen.findByText('Student list')).toBeInTheDocument()
    expect(screen.getByTestId('location')).toHaveTextContent(
      '/students?branchId=b-1&programId=p-hsc&hasDue=true',
    )
  })

  it('opens the filtered list from the keyboard too', async () => {
    const { user } = setup()
    const row = (await screen.findByText('SSC 2027')).closest('tr')!

    row.focus()
    await user.keyboard('{Enter}')

    expect(screen.getByTestId('location')).toHaveTextContent('programId=p-ssc')
  })

  it('ignores a malformed asOf in the URL', async () => {
    const { requests } = setup({ route: '/due-report?asOf=last-week' })

    expect(await screen.findByText(/· now ·/)).toBeInTheDocument()
    expect(requests.at(-1)!.search).toBe('')
  })

  it('asks for a branch first', async () => {
    const { requests } = setup({ branchId: null })

    expect(await screen.findByText('Select your branch first.')).toBeInTheDocument()
    expect(within(document.body).queryByLabelText('As of the end of (Dhaka)')).toBeNull()
    expect(requests).toHaveLength(0)
  })
})
