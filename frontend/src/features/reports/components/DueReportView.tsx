import { useNavigate, useSearchParams } from 'react-router'
import { dhakaDate } from '@/shared/lib/time'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { useDueReport } from '../api'
import type { DueReport, DueReportRow } from '../types'

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/

const columns: Column<DueReportRow>[] = [
  { key: 'program', header: 'Program', render: (r) => r.name },
  { key: 'students', header: 'Students', align: 'right', render: (r) => r.students },
  {
    key: 'payable',
    header: 'Payable',
    align: 'right',
    render: (r) => <Money amount={r.payable} />,
  },
  { key: 'paid', header: 'Paid', align: 'right', render: (r) => <Money amount={r.paid} /> },
  { key: 'due', header: 'Due', align: 'right', render: (r) => <Money amount={r.due} /> },
  {
    key: 'withDue',
    header: 'Students with due',
    align: 'right',
    render: (r) => r.studentsWithDue,
  },
]

/**
 * The branch due report (FR-DR-01..05): what students admitted at the selected branch still owe,
 * by program. Payments taken at any branch count. `?asOf=` in the URL shows the position at the
 * end of that Dhaka day; without it the report is the current state.
 */
export function DueReportView({ branchId }: { branchId: string }) {
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const today = dhakaDate()
  const requested = params.get('asOf') ?? ''
  const asOf = ISO_DATE.test(requested) ? requested : undefined
  const report = useDueReport(branchId, asOf)

  const setAsOf = (value: string | undefined) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        if (value) next.set('asOf', value)
        else next.delete('asOf')
        return next
      },
      { replace: true },
    )

  // FR-DR-05: the students behind a row, filtered to this branch, program and due > 0.
  const openStudents = (row: DueReportRow) =>
    void navigate(
      `/students?${new URLSearchParams({ branchId, programId: row.programId, hasDue: 'true' })}`,
    )

  return (
    <div>
      <div className="report-toolbar">
        <div className="field">
          <label htmlFor="due-as-of">As of the end of (Dhaka)</label>
          <input
            id="due-as-of"
            type="date"
            value={asOf ?? ''}
            max={today}
            onChange={(event) => setAsOf(event.target.value || undefined)}
          />
        </div>
        {asOf && (
          <Button variant="secondary" onClick={() => setAsOf(undefined)}>
            Show current
          </Button>
        )}
      </div>

      <QueryState query={report} loadingLabel="Loading due report…">
        {(data) => <ReportBody report={data} onRowClick={openStudents} />}
      </QueryState>
    </div>
  )
}

function ReportBody({
  report,
  onRowClick,
}: {
  report: DueReport
  onRowClick: (row: DueReportRow) => void
}) {
  const { totals } = report
  return (
    <>
      <p className="report-heading">
        <strong>
          {report.branchName} ({report.branchCode})
        </strong>{' '}
        · {report.asOf ? `as of the end of ${report.asOf}` : 'now'} · students admitted here,
        payments taken at any branch
      </p>

      <section aria-label="Totals">
        <dl className="summary-cards">
          <div className="summary-card">
            <dt>Students</dt>
            <dd>{totals.students}</dd>
          </div>
          <div className="summary-card">
            <dt>Payable</dt>
            <dd>
              <Money amount={totals.payable} />
            </dd>
          </div>
          <div className="summary-card">
            <dt>Paid</dt>
            <dd>
              <Money amount={totals.paid} />
            </dd>
          </div>
          <div className={totals.due > 0 ? 'summary-card summary-card-due' : 'summary-card'}>
            <dt>Due ({totals.studentsWithDue} students)</dt>
            <dd>
              <Money amount={totals.due} />
            </dd>
          </div>
        </dl>
      </section>

      <section className="panel" aria-labelledby="due-programs">
        <h2 id="due-programs">By program</h2>
        <p className="hint">
          Click a program to see its students who still owe money
          {report.asOf ? ' (the list shows their due today)' : ''}.
        </p>
        <DataTable
          columns={columns}
          rows={report.programs}
          getRowKey={(r) => r.programId}
          onRowClick={onRowClick}
          emptyMessage="No students admitted at this branch yet."
        />
      </section>
    </>
  )
}
