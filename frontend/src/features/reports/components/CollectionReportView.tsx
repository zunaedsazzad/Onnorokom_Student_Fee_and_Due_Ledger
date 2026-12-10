import { Link, useSearchParams } from 'react-router'
import { dhakaDate } from '@/shared/lib/time'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { collectionCsvUrl, useCollectionReport } from '../api'
import type { CollectionPayment, CollectionReport, CollectionReversal } from '../types'

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/

const studentCell = (row: { studentId: string; studentName: string; registrationNo: string }) => (
  <Link to={`/students/${row.studentId}`}>
    {row.studentName} <span className="mono hint">{row.registrationNo}</span>
  </Link>
)

const paymentColumns: Column<CollectionPayment>[] = [
  {
    key: 'receipt',
    header: 'Receipt',
    render: (p) => (
      <Link className="mono" to={`/receipts/${p.paymentId}`}>
        {p.receiptNo}
      </Link>
    ),
  },
  { key: 'student', header: 'Student', render: studentCell },
  { key: 'amount', header: 'Amount', align: 'right', render: (p) => <Money amount={p.amount} /> },
  { key: 'time', header: 'Received', render: (p) => <DateTime value={p.receivedAt} /> },
]

const reversalColumns: Column<CollectionReversal>[] = [
  { key: 'receipt', header: 'Receipt', render: (r) => <span className="mono">{r.receiptNo}</span> },
  { key: 'student', header: 'Student', render: studentCell },
  {
    key: 'amount',
    header: 'Amount',
    align: 'right',
    render: (r) => (
      <span className="amount-negative">
        −<Money amount={r.amount} />
      </span>
    ),
  },
  { key: 'reason', header: 'Reason', render: (r) => r.reason },
  { key: 'time', header: 'Reversed', render: (r) => <DateTime value={r.reversedAt} /> },
  {
    key: 'paid',
    header: 'Originally paid',
    render: (r) => <DateTime value={r.paymentReceivedAt} />,
  },
  { key: 'by', header: 'Reversed at', render: (r) => r.reversingBranchName },
]

/**
 * The দৈনিক collection report (FR-CL-01..07). The branch is the top dropdown; the date lives in
 * the URL (`?date=`) and defaults to today in Dhaka, so a report can be bookmarked or shared.
 */
export function CollectionReportView({ branchId }: { branchId: string }) {
  const [params, setParams] = useSearchParams()
  const today = dhakaDate()
  const requested = params.get('date') ?? ''
  const date = ISO_DATE.test(requested) ? requested : today
  const report = useCollectionReport(branchId, date)

  return (
    <div className="collection-report">
      <div className="report-toolbar no-print">
        <div className="field">
          <label htmlFor="report-date">Date (Dhaka)</label>
          <input
            id="report-date"
            type="date"
            value={date}
            max={today}
            onChange={(event) => {
              const value = event.target.value
              setParams(
                (prev) => {
                  const next = new URLSearchParams(prev)
                  if (!value || value === today) next.delete('date')
                  else next.set('date', value)
                  return next
                },
                { replace: true },
              )
            }}
          />
        </div>
        <Button variant="secondary" onClick={() => window.print()}>
          Print
        </Button>
        <a className="btn btn-secondary" href={collectionCsvUrl(branchId, date)} download>
          Download CSV
        </a>
      </div>

      <QueryState query={report} loadingLabel="Loading report…">
        {(data) => <ReportBody report={data} />}
      </QueryState>
    </div>
  )
}

function ReportBody({ report }: { report: CollectionReport }) {
  const { summary } = report
  return (
    <>
      <p className="report-heading">
        <strong>
          {report.branchName} ({report.branchCode})
        </strong>{' '}
        · {formatDay(report.date)}
      </p>

      <section aria-label="Summary">
        <dl className="summary-cards">
          <div className="summary-card">
            <dt>Payments</dt>
            <dd>{summary.paymentCount}</dd>
          </div>
          <div className="summary-card">
            <dt>Gross collected</dt>
            <dd>
              <Money amount={summary.grossCollected} />
            </dd>
          </div>
          <div className="summary-card">
            <dt>Reversed ({summary.reversalCount})</dt>
            <dd>
              <Money amount={summary.totalReversed} />
            </dd>
          </div>
          <div className="summary-card summary-card-net">
            <dt>Net cash</dt>
            <dd>
              <Money amount={summary.netCash} />
            </dd>
          </div>
        </dl>
      </section>

      <section className="panel" aria-labelledby="report-payments">
        <h2 id="report-payments">Payments</h2>
        <DataTable
          columns={paymentColumns}
          rows={report.payments}
          getRowKey={(p) => p.paymentId}
          emptyMessage="No payments on this day."
        />
      </section>

      <section className="panel" aria-labelledby="report-reversals">
        <h2 id="report-reversals">Reversals</h2>
        <p className="hint">
          Reversals made on this day of payments taken at this branch, whatever day they were paid.
        </p>
        <DataTable
          columns={reversalColumns}
          rows={report.reversals}
          getRowKey={(r) => r.reversalId}
          emptyMessage="No reversals on this day."
        />
      </section>
    </>
  )
}

const dayFormat = new Intl.DateTimeFormat('en-GB', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
})

/** "2026-12-10" → "Thursday, 10 December 2026"; a calendar date, so no time zone shift. */
function formatDay(isoDate: string): string {
  return dayFormat.format(new Date(`${isoDate}T00:00:00Z`))
}
