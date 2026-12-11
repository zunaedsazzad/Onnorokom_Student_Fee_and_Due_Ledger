import type { ReactNode } from 'react'
import { Icon } from './Icon'
import { useTNode } from '@/shared/i18n/lang'

export interface Column<T> {
  key: string
  header: ReactNode
  render: (row: T) => ReactNode
  align?: 'left' | 'right'
  /** Width of the column, e.g. '18%'. */
  width?: string
  /** Extra class on each body cell, e.g. 'mono' or 'muted'. */
  cellClassName?: string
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
  rowClassName?: (row: T) => string | undefined
  sort?: SortState
  onSortChange?: (sort: SortState) => void
  compact?: boolean
  /** Below this width the table scrolls sideways inside its panel. */
  minWidth?: number
  footer?: ReactNode
}

export function DataTable<T>({
  columns,
  rows,
  getRowKey,
  caption,
  emptyMessage = 'Nothing to show yet.',
  onRowClick,
  rowClassName,
  sort,
  onSortChange,
  compact,
  minWidth,
  footer,
}: DataTableProps<T>) {
  const tn = useTNode()
  const toggleSort = (key: string) =>
    onSortChange?.({
      key,
      direction: sort?.key === key && sort.direction === 'asc' ? 'desc' : 'asc',
    })

  return (
    <div className="table-scroll">
      <table
        className={compact ? 'tbl tbl-compact' : 'tbl'}
        style={minWidth ? { minWidth } : undefined}
      >
        {caption && <caption>{tn(caption)}</caption>}
        <thead>
          <tr>
            {columns.map((c) => {
              const sorted = sort && c.sortKey === sort.key
              return (
                <th
                  key={c.key}
                  scope="col"
                  className={
                    [c.align === 'right' && 'num', sorted && 'is-sorted']
                      .filter(Boolean)
                      .join(' ') || undefined
                  }
                  style={c.width ? { width: c.width } : undefined}
                  aria-sort={
                    sorted ? (sort.direction === 'asc' ? 'ascending' : 'descending') : undefined
                  }
                >
                  {c.sortKey && onSortChange ? (
                    <button
                      type="button"
                      className="sort-btn"
                      onClick={() => toggleSort(c.sortKey!)}
                    >
                      {tn(c.header)}
                      <Icon
                        name={
                          sorted ? (sort.direction === 'asc' ? 'arrowUp' : 'arrowDown') : 'sortable'
                        }
                        size={14}
                        strokeWidth={2.4}
                      />
                    </button>
                  ) : (
                    tn(c.header)
                  )}
                </th>
              )
            })}
          </tr>
        </thead>
        <tbody>
          {rows.length === 0 ? (
            <tr>
              <td colSpan={columns.length} className="empty-cell">
                {tn(emptyMessage)}
              </td>
            </tr>
          ) : (
            rows.map((row) => (
              <tr
                key={getRowKey(row)}
                className={
                  [onRowClick && 'row-link', rowClassName?.(row)].filter(Boolean).join(' ') ||
                  undefined
                }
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
                  <td
                    key={c.key}
                    className={
                      [c.align === 'right' && 'num', c.cellClassName].filter(Boolean).join(' ') ||
                      undefined
                    }
                  >
                    {c.render(row)}
                  </td>
                ))}
              </tr>
            ))
          )}
        </tbody>
        {footer && rows.length > 0 && <tfoot>{footer}</tfoot>}
      </table>
    </div>
  )
}
