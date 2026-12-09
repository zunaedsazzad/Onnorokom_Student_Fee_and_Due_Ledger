import type { ReactNode } from 'react'

export interface Column<T> {
  key: string
  header: ReactNode
  render: (row: T) => ReactNode
  align?: 'left' | 'right'
  /** Set to make the header a sort toggle; the value is sent to the server as `sort`. */
  sortKey?: string
}

export interface SortState {
  key: string
  direction: 'asc' | 'desc'
}

interface DataTableProps<T> {
  columns: Column<T>[]
  rows: T[]
  getRowKey: (row: T) => string
  caption?: ReactNode
  emptyMessage?: ReactNode
  onRowClick?: (row: T) => void
  sort?: SortState
  onSortChange?: (sort: SortState) => void
}

export function DataTable<T>({
  columns,
  rows,
  getRowKey,
  caption,
  emptyMessage = 'Nothing to show yet.',
  onRowClick,
  sort,
  onSortChange,
}: DataTableProps<T>) {
  const toggleSort = (key: string) =>
    onSortChange?.({
      key,
      direction: sort?.key === key && sort.direction === 'asc' ? 'desc' : 'asc',
    })

  return (
    <table className="table">
      {caption && <caption>{caption}</caption>}
      <thead>
        <tr>
          {columns.map((c) => (
            <th
              key={c.key}
              scope="col"
              className={c.align === 'right' ? 'num' : undefined}
              aria-sort={
                sort && c.sortKey === sort.key
                  ? sort.direction === 'asc'
                    ? 'ascending'
                    : 'descending'
                  : undefined
              }
            >
              {c.sortKey && onSortChange ? (
                <button
                  type="button"
                  className="sort-button"
                  onClick={() => toggleSort(c.sortKey!)}
                >
                  {c.header}
                  {sort?.key === c.sortKey && (sort.direction === 'asc' ? ' ▲' : ' ▼')}
                </button>
              ) : (
                c.header
              )}
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {rows.length === 0 ? (
          <tr>
            <td colSpan={columns.length} className="table-empty">
              {emptyMessage}
            </td>
          </tr>
        ) : (
          rows.map((row) => (
            <tr
              key={getRowKey(row)}
              className={onRowClick ? 'row-clickable' : undefined}
              tabIndex={onRowClick ? 0 : undefined}
              onClick={onRowClick ? () => onRowClick(row) : undefined}
              onKeyDown={
                onRowClick
                  ? (e) => {
                      if (e.key === 'Enter') onRowClick(row)
                    }
                  : undefined
              }
            >
              {columns.map((c) => (
                <td key={c.key} className={c.align === 'right' ? 'num' : undefined}>
                  {c.render(row)}
                </td>
              ))}
            </tr>
          ))
        )}
      </tbody>
    </table>
  )
}
