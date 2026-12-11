import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { AuditLogPage } from '@/pages/AuditLogPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'

const entry = (over: object) => ({
  id: 'a-1',
  at: '2026-12-12T10:00:00+06:00',
  action: 'Updated',
  entityType: 'Course',
  entityId: '01a26690-9eb0-7daf-8b06-79e07580c2c7',
  actor: null,
  changes: { fee: { old: 6000, new: 6500 } },
  ...over,
})

describe('Audit log (EX-10)', () => {
  it('shows old and new values, the cashier, and filters by kind of record', async () => {
    const queries: string[] = []
    server.use(
      mock.get(`${API}/audit-log`, ({ request }) => {
        queries.push(new URL(request.url).search)
        return HttpResponse.json({
          items: [
            entry({}),
            entry({
              id: 'a-2',
              action: 'Created',
              entityType: 'Payment',
              actor: 'Salma Akter',
              changes: { amount: 1500, method: 'Cash' },
            }),
          ],
          page: 1,
          size: 25,
          totalItems: 2,
          totalPages: 1,
        })
      }),
    )
    const user = userEvent.setup()
    renderWithProviders(<AuditLogPage />, { route: '/audit-log' })

    const rows = await screen.findAllByRole('row')
    expect(rows[1]).toHaveTextContent('Updated Course')
    expect(rows[1]).toHaveTextContent('fee6000 → 6500')
    expect(rows[1]).toHaveTextContent('Office')
    expect(within(rows[2]!).getByText('Salma Akter')).toBeInTheDocument()
    expect(rows[2]).toHaveTextContent('amount1500')

    await user.selectOptions(screen.getByLabelText('Kind of record'), 'Payment')
    expect(queries.at(-1)).toContain('entityType=Payment')
  })
})
