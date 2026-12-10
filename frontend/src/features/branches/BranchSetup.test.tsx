import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { SetupPage } from '@/pages/SetupPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import { BranchSelector } from './BranchSelector'
import type { Branch } from './types'

const mirpur: Branch = {
  id: 'b-1',
  name: 'Mirpur',
  code: '001',
  createdAt: '2026-12-10T12:00:00+06:00',
}

/** In-memory /branches backed by `rows`; POST appends, like the real API. */
function useBranchApi(rows: Branch[]) {
  const posted: unknown[] = []
  server.use(
    mock.get(`${API}/branches`, () => HttpResponse.json(rows)),
    mock.post(`${API}/branches`, async ({ request }) => {
      const body = (await request.json()) as { name: string; code: string }
      posted.push(body)
      const created = { ...body, id: `b-${rows.length + 1}`, createdAt: mirpur.createdAt }
      rows.push(created)
      return HttpResponse.json(created, { status: 201 })
    }),
  )
  return posted
}

function renderSetup() {
  return renderWithProviders(
    <>
      <BranchSelector />
      <SetupPage />
    </>,
  )
}

describe('Setup › Branches', () => {
  it('lists branches with their 3-digit code', async () => {
    useBranchApi([mirpur])
    renderSetup()

    const table = await screen.findByRole('table')
    expect(within(table).getByText('001')).toBeInTheDocument()
    expect(within(table).getByText('Mirpur')).toBeInTheDocument()
  })

  it('shows an empty state when there are no branches', async () => {
    useBranchApi([])
    renderSetup()

    expect(await screen.findByText(/No branches yet/)).toBeInTheDocument()
  })

  it('adds a branch, shows it in the table and the top dropdown, and selects it', async () => {
    const posted = useBranchApi([])
    const user = userEvent.setup()
    renderSetup()
    await screen.findByText(/No branches yet/)

    await user.type(screen.getByLabelText('Branch name'), '  Mirpur   DOHS ')
    await user.type(screen.getByLabelText('Code'), '007')
    await user.click(screen.getByRole('button', { name: 'Add branch' }))

    expect(await screen.findByText('Branch 007 · Mirpur DOHS added')).toBeInTheDocument()
    expect(posted).toEqual([{ name: 'Mirpur DOHS', code: '007' }])
    expect(within(screen.getByRole('table')).getByText('Mirpur DOHS')).toBeInTheDocument()

    const dropdown = screen.getByRole('combobox', { name: 'Branch' })
    await waitFor(() => expect(dropdown).toHaveValue('b-1'))
    expect(screen.getByLabelText('Branch name')).toHaveValue('')
  })

  it('blocks invalid input before calling the server', async () => {
    const posted = useBranchApi([])
    const user = userEvent.setup()
    renderSetup()

    await user.type(screen.getByLabelText('Code'), '000')
    await user.click(screen.getByRole('button', { name: 'Add branch' }))

    expect(await screen.findByText('Name is required.')).toBeInTheDocument()
    expect(screen.getByText(/Code must be 3 digits/)).toBeInTheDocument()
    expect(screen.getByLabelText('Code')).toHaveAttribute('aria-invalid', 'true')
    expect(posted).toHaveLength(0)
  })

  it('shows a duplicate code from the server next to the code field', async () => {
    useBranchApi([mirpur])
    server.use(
      mock.post(`${API}/branches`, () =>
        HttpResponse.json(
          {
            status: 409,
            code: 'BRANCH_CODE_TAKEN',
            detail: 'Branch code 001 is already used by another branch.',
            errors: { code: ['Branch code 001 is already used by another branch.'] },
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    )
    const user = userEvent.setup()
    renderSetup()

    await user.type(screen.getByLabelText('Branch name'), 'Uttara')
    await user.type(screen.getByLabelText('Code'), '001')
    await user.click(screen.getByRole('button', { name: 'Add branch' }))

    const codeInput = screen.getByLabelText('Code')
    await waitFor(() => expect(codeInput).toHaveAttribute('aria-invalid', 'true'))
    expect(codeInput).toHaveAccessibleDescription(
      'Branch code 001 is already used by another branch.',
    )
    expect(screen.getByLabelText('Branch name')).toHaveValue('Uttara')
  })
})
