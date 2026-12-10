import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { Route, Routes, useLocation } from 'react-router'
import { StudentsPage } from '@/pages/StudentsPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { Paged, StudentListItem } from './types'

const item = (id: string, name: string, due: number): StudentListItem => ({
  id,
  registrationNo: `00126000${id.slice(-2)}`,
  name,
  mobile: '01712345678',
  programId: 'p-1',
  programName: 'HSC 2027',
  admissionBranchId: 'b-1',
  admissionBranchName: 'Mirpur',
  totalPayable: 15300,
  paidAmount: 15300 - due,
  due,
  admittedAt: '2026-12-10T12:00:00+06:00',
})

function useListApi(pages: (url: URL) => Paged<StudentListItem>) {
  const requests: URL[] = []
  server.use(
    mock.get(`${API}/branches`, () =>
      HttpResponse.json([{ id: 'b-1', name: 'Mirpur', code: '001', createdAt: '' }]),
    ),
    mock.get(`${API}/programs`, () =>
      HttpResponse.json([{ id: 'p-1', name: 'HSC 2027', createdAt: '', courses: [] }]),
    ),
    mock.get(`${API}/students`, ({ request }) => {
      const url = new URL(request.url)
      requests.push(url)
      return HttpResponse.json(pages(url))
    }),
  )
  return requests
}

const onePage = (items: StudentListItem[], page = 1, totalPages = 1): Paged<StudentListItem> => ({
  items,
  page,
  size: 20,
  totalItems: totalPages > 1 ? totalPages * 20 : items.length,
  totalPages,
})

function LocationProbe() {
  const location = useLocation()
  return <output data-testid="location">{location.pathname + location.search}</output>
}

function renderList(route = '/students') {
  return renderWithProviders(
    <>
      <Routes>
        <Route path="/students" element={<StudentsPage />} />
        <Route path="/students/:studentId" element={<p>Details page</p>} />
      </Routes>
      <LocationProbe />
    </>,
    { route },
  )
}

const lastQuery = (requests: URL[]) => Object.fromEntries(requests.at(-1)!.searchParams)
const location = () => screen.getByTestId('location')

describe('Student list', () => {
  it('shows name, mobile, program, payable, paid and due for each student', async () => {
    useListApi(() => onePage([item('s-01', 'Rahim Uddin', 6000)]))
    renderList()

    const row = (await screen.findByText('Rahim Uddin')).closest('tr')!
    expect(within(row).getByText('HSC 2027')).toBeInTheDocument()
    expect(within(row).getByText('01712345678')).toBeInTheDocument()
    expect(within(row).getByText('৳ 15,300')).toBeInTheDocument()
    expect(within(row).getByText('৳ 9,300')).toBeInTheDocument()
    expect(within(row).getByText('৳ 6,000')).toBeInTheDocument()
    expect(screen.getByText('1 student')).toBeInTheDocument()
  })

  it('searches after typing pauses, keeps it in the URL and goes back to page 1', async () => {
    const requests = useListApi(() => onePage([]))
    const user = userEvent.setup()
    renderList('/students?page=3')
    await screen.findByText(/No students yet/)

    await user.type(screen.getByLabelText('Search'), 'rah')

    // Wait for the request itself, not the URL: the fetch goes out a render after the URL changes,
    // which a slow CI runner makes visible. The debounce alone takes 300 ms of the wait.
    await waitFor(() => expect(lastQuery(requests)).toEqual({ q: 'rah', size: '20' }), {
      timeout: 3000,
    })
    expect(location()).toHaveTextContent('/students?q=rah')
    expect(requests.filter((r) => r.searchParams.has('q'))).toHaveLength(1)
    expect(await screen.findByText('No students match these filters.')).toBeInTheDocument()
  })

  it('filters by branch, program and due, and sends them to the server', async () => {
    const requests = useListApi(() => onePage([]))
    const user = userEvent.setup()
    renderList()
    await screen.findByRole('option', { name: 'Mirpur' })
    await screen.findByRole('option', { name: 'HSC 2027' })

    await user.selectOptions(screen.getByLabelText('Branch'), 'Mirpur')
    await user.selectOptions(screen.getByLabelText('Program'), 'HSC 2027')
    await user.click(screen.getByLabelText('Due > 0 only'))

    await waitFor(() =>
      expect(lastQuery(requests)).toEqual({
        branchId: 'b-1',
        programId: 'p-1',
        hasDue: 'true',
        size: '20',
      }),
    )
    expect(location()).toHaveTextContent('/students?branchId=b-1&programId=p-1&hasDue=true')
  })

  it('restores search, filters, sort and page from a shared link', async () => {
    const requests = useListApi(() => onePage([item('s-01', 'Rahim Uddin', 6000)], 2, 3))
    renderList('/students?q=rahim&hasDue=true&sort=-due&page=2')

    await screen.findByText('Rahim Uddin')
    expect(lastQuery(requests)).toEqual({
      q: 'rahim',
      hasDue: 'true',
      sort: '-due',
      page: '2',
      size: '20',
    })
    expect(screen.getByLabelText('Search')).toHaveValue('rahim')
    expect(screen.getByLabelText('Due > 0 only')).toBeChecked()
    expect(screen.getByRole('columnheader', { name: /Due/ })).toHaveAttribute(
      'aria-sort',
      'descending',
    )
    expect(screen.getByText('Page 2 of 3')).toBeInTheDocument()
  })

  it('sorts by clicking a column header and pages with Next', async () => {
    const requests = useListApi((url) =>
      onePage([item('s-01', 'Rahim Uddin', 6000)], Number(url.searchParams.get('page') ?? 1), 3),
    )
    const user = userEvent.setup()
    renderList()
    await screen.findByText('Rahim Uddin')

    await user.click(screen.getByRole('button', { name: 'Due' }))
    await waitFor(() => expect(lastQuery(requests).sort).toBe('due'))
    await user.click(screen.getByRole('button', { name: /Due/ }))
    await waitFor(() => expect(lastQuery(requests).sort).toBe('-due'))

    await user.click(screen.getByRole('button', { name: 'Next →' }))
    await waitFor(() =>
      expect(lastQuery(requests)).toEqual({ sort: '-due', page: '2', size: '20' }),
    )
    expect(await screen.findByText('Page 2 of 3')).toBeInTheDocument()
  })

  it('opens the student details when a row is clicked', async () => {
    useListApi(() => onePage([item('s-01', 'Rahim Uddin', 6000)]))
    const user = userEvent.setup()
    renderList()

    await user.click(await screen.findByText('Rahim Uddin'))

    expect(await screen.findByText('Details page')).toBeInTheDocument()
    expect(location()).toHaveTextContent('/students/s-01')
  })
})
