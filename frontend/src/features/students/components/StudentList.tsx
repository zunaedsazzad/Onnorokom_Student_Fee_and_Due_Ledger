import { Link, useNavigate } from 'react-router'
import { useBranches } from '@/features/branches/api'
import { usePrograms } from '@/features/programs/api'
import { useMediaQuery, PHONE } from '@/shared/hooks/useMediaQuery'
import { formatTaka } from '@/shared/lib/money'
import { DataTable, type Column, type SortState } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { ErrorMessage } from '@/shared/ui/ErrorMessage'
import { EmptyState, TableSkeleton } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import { Pagination } from '@/shared/ui/Pagination'
import { studentListCsvUrl, useStudentList } from '../api'
import type { StudentListItem, StudentSort } from '../types'
import { DEFAULT_SORT, useStudentListParams } from '../useStudentListParams'
import { StudentSearchBox } from './StudentSearchBox'
import { useT } from '@/shared/i18n/lang'

const paidPercent = (s: StudentListItem) =>
  s.totalPayable > 0 ? Math.round((s.paidAmount / s.totalPayable) * 100) : 100

/** Due with a "Paid" badge when settled, or a thin paid-so-far meter. */
function DueCell({ student }: { student: StudentListItem }) {
  const pct = paidPercent(student)
  const t = useT()
  return (
    <div className="due-cell">
      {student.due === 0 ? (
        <>
          <Money amount={0} tone="muted" />
          <span className="badge badge-paid">
            <Icon name="check" size={12} strokeWidth={3} />
            {t('Paid')}
          </span>
        </>
      ) : (
        <>
          <Money amount={student.due} tone="due" />
          <span className="mini-meter" role="img" aria-label={t('{pct}% paid', { pct })}>
            <span style={{ width: `${pct}%` }} />
          </span>
        </>
      )}
    </div>
  )
}

const columns: Column<StudentListItem>[] = [
  {
    key: 'registrationNo',
    header: 'Reg. no',
    width: '11.5%',
    cellClassName: 'mono',
    render: (s) => s.registrationNo,
  },
  {
    key: 'name',
    header: 'Name',
    width: '16%',
    sortKey: 'name',
    render: (s) => (
      <Link className="cell-name" to={`/students/${s.id}`} onClick={(e) => e.stopPropagation()}>
        {s.name}
      </Link>
    ),
  },
  {
    key: 'mobile',
    header: 'Mobile',
    width: '11.5%',
    cellClassName: 'mono',
    render: (s) => s.mobile,
  },
  {
    key: 'program',
    header: 'Program',
    width: '20%',
    cellClassName: 'prog',
    render: (s) => s.programName,
  },
  {
    key: 'payable',
    header: 'Payable',
    align: 'right',
    width: '9%',
    render: (s) => <Money amount={s.totalPayable} />,
  },
  {
    key: 'paid',
    header: 'Paid',
    align: 'right',
    width: '9%',
    render: (s) => <Money amount={s.paidAmount} />,
  },
  {
    key: 'due',
    header: 'Due',
    align: 'right',
    width: '11%',
    sortKey: 'due',
    render: (s) => <DueCell student={s} />,
  },
  {
    key: 'admittedAt',
    header: 'Admitted',
    width: '12%',
    sortKey: 'admittedAt',
    cellClassName: 'muted',
    render: (s) => <DateTime value={s.admittedAt} />,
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
  const phone = useMediaQuery(PHONE)
  const filtered = Boolean(query.q || query.branchId || query.programId || query.hasDue)
  const t = useT()
  const countLabel = t(list.data?.totalItems === 1 ? '{n} student' : '{n} students', {
    n: list.data?.totalItems ?? 0,
  })

  return (
    <>
      <section className="panel" role="search" aria-label={t('Filter students')}>
        <div className="filters">
          <StudentSearchBox value={query.q ?? ''} onSearch={(q) => update({ q })} />
          <div className="field">
            <label className="label" htmlFor="filter-branch">
              {t('Branch')}
            </label>
            <span className="select-wrap">
              <select
                id="filter-branch"
                className="select"
                value={query.branchId ?? ''}
                onChange={(e) => update({ branchId: e.target.value })}
              >
                <option value="">{t('All branches')}</option>
                {branches.data?.map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </select>
              <Icon name="chevronDown" size={16} strokeWidth={2.2} />
            </span>
          </div>
          <div className="field">
            <label className="label" htmlFor="filter-program">
              {t('Program')}
            </label>
            <span className="select-wrap">
              <select
                id="filter-program"
                className="select"
                value={query.programId ?? ''}
                onChange={(e) => update({ programId: e.target.value })}
              >
                <option value="">{t('All programs')}</option>
                {programs.data?.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
              <Icon name="chevronDown" size={16} strokeWidth={2.2} />
            </span>
          </div>
          <div className="field f-due">
            <label className={query.hasDue ? 'check-inline is-on' : 'check-inline'}>
              <input
                className="checkbox"
                type="checkbox"
                checked={query.hasDue ?? false}
                onChange={(e) => update({ hasDue: e.target.checked })}
              />
              {t('Due > 0 only')}
            </label>
          </div>
        </div>
        {/* EX-12: every student these filters match, not only this page. */}
        <div className="filter-foot">
          <a className="btn btn-secondary btn-small" href={studentListCsvUrl(query)} download>
            <Icon name="download" />
            {t('Download CSV')}
          </a>
        </div>
      </section>

      {list.isPending ? (
        <TableSkeleton
          label="Loading students…"
          columns="1.2fr 1.6fr 1.2fr 2fr 1fr 1fr 1.1fr 1.2fr"
        />
      ) : list.isError ? (
        <ErrorMessage error={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <section
          className={
            list.isFetching ? 'panel panel-flush busy-wrap is-busy' : 'panel panel-flush busy-wrap'
          }
          aria-busy={list.isFetching || undefined}
        >
          {list.isFetching && <span className="busy-bar" />}
          {list.data.items.length === 0 ? (
            filtered ? (
              <EmptyState icon="searchOff" detail="Check the spelling, or try the mobile number.">
                No students match these filters.
              </EmptyState>
            ) : (
              <EmptyState icon="users">
                {t('No students yet. Admit the first one on the ভর্তি page.')}
              </EmptyState>
            )
          ) : !phone ? (
            <div className="list-caption">
              <DataTable
                caption={countLabel}
                columns={columns}
                rows={list.data.items}
                getRowKey={(s) => s.id}
                onRowClick={(s) => void navigate(`/students/${s.id}`)}
                sort={toSortState(sort)}
                onSortChange={(next) => update({ sort: fromSortState(next) })}
                minWidth={900}
              />
            </div>
          ) : (
            <div style={{ padding: 14 }}>
              <p className="hint" style={{ margin: '0 2px 10px' }}>
                {countLabel}
              </p>
              <ul className="s-cards">
                {list.data.items.map((s) => (
                  <li key={s.id}>
                    <Link className="s-card" to={`/students/${s.id}`}>
                      <div className="s-card-top">
                        <div style={{ minWidth: 0 }}>
                          <b style={{ fontSize: 16 }}>{s.name}</b>
                          <span className="cell-sub mono">{s.registrationNo}</span>
                        </div>
                        <div className="s-card-due">
                          <span className="cell-sub">{t('Due')}</span>
                          <b className={s.due > 0 ? 'money-due' : 'muted'}>{formatTaka(s.due)}</b>
                        </div>
                      </div>
                      <span className="cell-sub">{s.programName}</span>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                        <span
                          className="mini-meter"
                          style={{ flex: 1, width: 'auto' }}
                          role="img"
                          aria-label={t('{pct}% paid', { pct: paidPercent(s) })}
                        >
                          <span style={{ width: `${paidPercent(s)}%` }} />
                        </span>
                        <span className="cell-sub" style={{ whiteSpace: 'nowrap' }}>
                          {t('{paid} of {payable}', {
                            paid: formatTaka(s.paidAmount),
                            payable: formatTaka(s.totalPayable),
                          })}
                        </span>
                      </div>
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          )}
          <Pagination
            page={list.data.page}
            totalPages={list.data.totalPages}
            onPageChange={(page) => update({ page })}
          />
        </section>
      )}
    </>
  )
}
