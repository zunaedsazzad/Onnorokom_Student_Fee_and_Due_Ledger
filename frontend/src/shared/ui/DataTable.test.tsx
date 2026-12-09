import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { DataTable, type Column } from './DataTable'

interface Row {
  id: string
  name: string
  due: number
}

const columns: Column<Row>[] = [
  { key: 'name', header: 'Name', render: (r) => r.name, sortKey: 'name' },
  { key: 'due', header: 'Due', render: (r) => r.due, align: 'right', sortKey: 'due' },
]

describe('DataTable', () => {
  it('shows the empty message when there are no rows', () => {
    render(
      <DataTable
        columns={columns}
        rows={[]}
        getRowKey={(r) => r.id}
        emptyMessage="No students yet."
      />,
    )

    expect(screen.getByText('No students yet.')).toBeInTheDocument()
  })

  it('opens a row by click or Enter', async () => {
    const onRowClick = vi.fn()
    const user = userEvent.setup()
    render(
      <DataTable
        columns={columns}
        rows={[{ id: '1', name: 'Rahim', due: 7300 }]}
        getRowKey={(r) => r.id}
        onRowClick={onRowClick}
      />,
    )

    await user.click(screen.getByText('Rahim'))
    screen.getByText('Rahim').closest('tr')!.focus()
    await user.keyboard('{Enter}')

    expect(onRowClick).toHaveBeenCalledTimes(2)
  })

  it('toggles sort direction on the active column', async () => {
    const onSortChange = vi.fn()
    const user = userEvent.setup()
    render(
      <DataTable
        columns={columns}
        rows={[]}
        getRowKey={(r) => r.id}
        sort={{ key: 'due', direction: 'asc' }}
        onSortChange={onSortChange}
      />,
    )

    await user.click(screen.getByRole('button', { name: /Due/ }))
    await user.click(screen.getByRole('button', { name: /Name/ }))

    expect(onSortChange).toHaveBeenNthCalledWith(1, { key: 'due', direction: 'desc' })
    expect(onSortChange).toHaveBeenNthCalledWith(2, { key: 'name', direction: 'asc' })
    expect(screen.getByRole('columnheader', { name: /Due/ })).toHaveAttribute(
      'aria-sort',
      'ascending',
    )
  })
})
