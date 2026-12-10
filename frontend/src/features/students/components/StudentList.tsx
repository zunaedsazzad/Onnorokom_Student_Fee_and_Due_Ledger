import { useNavigate } from 'react-router'
import { useBranches } from '@/features/branches/api'
import { usePrograms } from '@/features/programs/api'
import { DataTable, type Column, type SortState } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { ErrorMessage } from '@/shared/ui/ErrorMessage'
import { Spinner } from '@/shared/ui/feedback'
import { Money } from '@/shared/ui/Money'
import { Pagination } from '@/shared/ui/Pagination'
import { useStudentList } from '../api'
import type { StudentListItem, StudentSort } from '../types'
import { DEFAULT_SORT, useStudentListParams } from '../useStudentListParams'
import { StudentSearchBox } from './StudentSearchBox'

const columns: Column<StudentListItem>[] = [
  {
    key: 'registrationNo',
    header: 'Reg. no',
    render: (s) => <span className="mono">{s.registrationNo}</span>,
  },
  { key: 'name', header: 'Name', render: (s) => s.name, sortKey: 'name' },
  { key: 'mobile', header: 'Mobile', render: (s) => <span className="mono">{s.mobile}</span> },
  { key: 'program', header: 'Program', render: (s) => s.programName },
  {
    key: 'payable',
    header: 'Payable',
    align: 'right',
    render: (s) => <Money amount={s.totalPayable} />,
  },
  { key: 'paid', header: 'Paid', align: 'right', render: (s) => <Money amount={s.paidAmount} /> },
  {
    key: 'due',
    header: 'Due',
    align: 'right',
    render: (s) => <Money amount={s.due} />,
    sortKey: 'due',
  },
  {
    key: 'admittedAt',
    header: 'Admitted',
    render: (s) => <DateTime value={s.admittedAt} />,
    sortKey: 'admittedAt',
  },
]

const toSortState = (sort: StudentSort): SortState =>
  sort.startsWith('-') ? { key: sort.slice(1), direction: 'desc' } : { key: sort, direction: 'asc' }

const fromSortState = ({ key, direction }: SortState) =>
  (direction === 'desc' ? `-${key}` : key) as StudentSort

/** Searchable, filterable, sortable and paged student list; all state is in the URL (FR-SL-01..05). */
export function StudentList() {
  const { query, update } = useStudentListParams()
  const list = useStudentList(query)
  const branches = useBranches()
  const programs = usePrograms()
  const navigate = useNavigate()
  const sort = query.sort ?? DEFAULT_SORT

  return (
    <>
      <div className="filter-bar" role="search" aria-label="Filter students">
        <StudentSearchBox value={query.q ?? ''} onSearch={(q) => update({ q })} />
        <div className="field">
          <label htmlFor="filter-branch">Branch</label>
          <select
            id="filter-branch"
            value={query.branchId ?? ''}
            onChange={(e) => update({ branchId: e.target.value })}
          >
            <option value="">All branches</option>
            {branches.data?.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="filter-program">Program</label>
          <select
            id="filter-program"
            value={query.programId ?? ''}
            onChange={(e) => update({ programId: e.target.value })}
          >
            <option value="">All programs</option>
            {programs.data?.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </select>
        </div>
        <label className="check-filter">
          <input
            type="checkbox"
            checked={query.hasDue ?? false}
            onChange={(e) => update({ hasDue: e.target.checked })}
          />
          Due &gt; 0 only
        </label>
      </div>

      {list.isPending ? (
        <Spinner label="Loading students…" />
      ) : list.isError ? (
        <ErrorMessage error={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <div aria-busy={list.isFetching || undefined}>
          <DataTable
            caption={`${list.data.totalItems} student${list.data.totalItems === 1 ? '' : 's'}`}
            columns={columns}
            rows={list.data.items}
            getRowKey={(s) => s.id}
            emptyMessage={
              query.q || query.branchId || query.programId || query.hasDue
                ? 'No students match these filters.'
                : 'No students yet. Admit the first one on the ভর্তি page.'
            }
            onRowClick={(s) => void navigate(`/students/${s.id}`)}
            sort={toSortState(sort)}
            onSortChange={(next) => update({ sort: fromSortState(next) })}
          />
          <Pagination
            page={list.data.page}
            totalPages={list.data.totalPages}
            onPageChange={(page) => update({ page })}
          />
        </div>
      )}
    </>
  )
}
