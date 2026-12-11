import { Link, useSearchParams } from 'react-router'
import { usePrinting } from '@/shared/hooks/usePrinting'
import { formatTaka } from '@/shared/lib/money'
import { addDays, dhakaDate, formatDhakaDateTime } from '@/shared/lib/time'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { EmptyState, PanelTitle, ReportSkeleton } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { collectionCsvUrl, useCollectionReport } from '../api'
import type { CollectionPayment, CollectionReport, CollectionReversal } from '../types'
import { getLang, translate, useT } from '@/shared/i18n/lang'

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/

const studentCell = (row: { studentId: string; studentName: string; registrationNo: string }) => (
  <>
    <Link to={`/students/${row.studentId}`}>{row.studentName}</Link>{' '}
    <span className="mono muted" style={{ fontSize: 12.5 }}>
      {row.registrationNo}
    </span>
  </>
)

const paymentColumns: Column<CollectionPayment>[] = [
  {
    key: 'receipt',
    header: 'Receipt',
    width: '18%',
    render: (p) => (
      <Link
        className="mono"
        to={`/receipts/${p.paymentId}`}
        title={translate('Open the printable receipt', getLang())}
      >
        {p.receiptNo}
      </Link>
    ),
  },
  {
    key: 'student',
    header: 'Student',
    width: '32%',
    cellClassName: 'stu-cell',
    render: studentCell,
  },
  {
    key: 'amount',
    header: 'Amount',
    align: 'right',
    width: '16%',
    render: (p) => <Money amount={p.amount} />,
  },
  {
    // EX-02/03: how it was paid and who took it.
    key: 'method',
    header: 'Paid by',
    width: '12%',
    render: (p) => (
      <>
        {translate(p.method ?? 'Cash', getLang())}
        {p.transactionId && <div className="cell-sub mono">{p.transactionId}</div>}
        {p.cashierName && <div className="cell-sub">{p.cashierName}</div>}
      </>
    ),
  },
  {
    key: 'time',
    header: 'Received',
    width: '22%',
    render: (p) => <DateTime value={p.receivedAt} />,
  },
]

const reversalColumns: Column<CollectionReversal>[] = [
  {
    key: 'receipt',
    header: 'Receipt',
    width: '12%',
    render: (r) => (
      <span className="mono" style={{ fontWeight: 600 }}>
        {r.receiptNo}
      </span>
    ),
  },
  {
    key: 'student',
    header: 'Student',
    width: '17%',
    cellClassName: 'stu-cell',
    render: studentCell,
  },
  {
    key: 'amount',
    header: 'Amount',
    align: 'right',
    width: '11%',
    render: (r) => <Money amount={-r.amount} />,
  },
  { key: 'reason', header: 'Reason', width: '22%', render: (r) => r.reason },
  {
    key: 'time',
    header: 'Reversed',
    width: '14%',
    render: (r) => <DateTime value={r.reversedAt} />,
  },
  {
    key: 'paid',
    header: 'Originally paid',
    width: '14%',
    cellClassName: 'muted',
    render: (r) => <DateTime value={r.paymentReceivedAt} />,
  },
  { key: 'by', header: 'Reversed at', width: '10%', render: (r) => r.reversingBranchName },
]

/**
 * The দৈনিক collection report (FR-CL-01..07). The branch is the sidebar's; the date lives in the
 * URL (`?date=`) and defaults to today in Dhaka, so a report can be bookmarked or shared.
 */
export function CollectionReportView({ branchId }: { branchId: string }) {
  const [params, setParams] = useSearchParams()
  const today = dhakaDate()
  const requested = params.get('date') ?? ''
  const date = ISO_DATE.test(requested) && requested <= today ? requested : today
  const report = useCollectionReport(branchId, date)
  const { printing, printedAt } = usePrinting()
  const t = useT()

  const setDate = (value: string) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        if (!value || value === today) next.delete('date')
        else next.set('date', value)
        return next
      },
      { replace: true },
    )

  return (
    <div className="collection-report stack">
      <div className="toolbar no-print">
        <div className="day-nav">
          <Button
            variant="secondary"
            aria-label={t('Previous day')}
            onClick={() => setDate(addDays(date, -1))}
          >
            <Icon name="chevronLeft" size={20} strokeWidth={2.2} />
          </Button>
          <div className="field">
            <label className="label" htmlFor="report-date">
              {t('Date (Dhaka)')}
            </label>
            <input
              id="report-date"
              className="input"
              type="date"
              value={date}
              max={today}
              style={{ width: 170 }}
              onChange={(event) => setDate(event.target.value)}
            />
          </div>
          <Button
            variant="secondary"
            aria-label={t('Next day')}
            disabled={date >= today}
            onClick={() => setDate(addDays(date, 1))}
          >
            <Icon name="chevronRight" size={20} strokeWidth={2.2} />
          </Button>
        </div>
        <Button variant="secondary" onClick={() => window.print()}>
          <Icon name="printer" />
          {t('Print')}
        </Button>
        <a className="btn btn-secondary" href={collectionCsvUrl(branchId, date)} download>
          <Icon name="download" />
          {t('Download CSV')}
        </a>
      </div>
      <QueryState query={report} loading={<ReportSkeleton label="Loading report…" />}>
        {(data) => (
          <>
            <ReportBody report={data} isToday={date === today} />
            {printing && <PrintedReport report={data} printedAt={printedAt} />}
          </>
        )}
      </QueryState>
    </div>
  )
}

function ReportBody({ report, isToday }: { report: CollectionReport; isToday: boolean }) {
  const { summary } = report
  const quiet = summary.paymentCount === 0 && summary.reversalCount === 0
  const t = useT()
  const paymentCount = t(summary.paymentCount === 1 ? '{n} payment' : '{n} payments', {
    n: summary.paymentCount,
  })
  return (
    <div className="stack screen-only">
      <div className="report-head">
        <div className="report-head-text">
          <span className="eyebrow">{t('Daily collection report')}</span>
          <h2>
            <span>
              {report.branchName} ({report.branchCode})
            </span>{' '}
            · {formatDay(report.date)}
          </h2>
        </div>
        {isToday && (
          <span className="badge badge-live">
            <span className="dot" />
            {t('Today · still open')}
          </span>
        )}
      </div>

      <section aria-label={t('Summary')}>
        <dl className="cards">
          <div className={quiet ? 'card card-zero' : 'card'}>
            <dt>{t('Payments')}</dt>
            <dd>{summary.paymentCount}</dd>
            <span className="card-sub">{t('receipts issued')}</span>
          </div>
          <div className={quiet ? 'card card-zero' : 'card'}>
            <dt>{t('Gross collected')}</dt>
            <dd>
              <Money amount={summary.grossCollected} />
            </dd>
            <span className="card-sub">{t('before reversals')}</span>
          </div>
          <div className={quiet ? 'card card-zero' : 'card'}>
            <dt>
              <Icon name="undo" size={15} strokeWidth={2.2} />
              {t('Reversed ({n})', { n: summary.reversalCount })}
            </dt>
            <dd className={summary.totalReversed > 0 ? 'money-neg' : undefined}>
              <Money amount={summary.totalReversed} />
            </dd>
            <span className="card-sub">{t('taken back out')}</span>
          </div>
          <div className={summary.netCash < 0 ? 'card card-net is-neg' : 'card card-net'}>
            <dt>{t('Net cash')}</dt>
            <dd>
              <Money amount={summary.netCash} />
            </dd>
            <span className="card-sub" style={{ color: 'inherit' }}>
              {t('should be in the drawer')}
            </span>
          </div>
        </dl>
        <MethodSplit summary={summary} />
      </section>

      <section className="panel panel-flush" aria-labelledby="report-payments">
        <div className="panel-head">
          <PanelTitle id="report-payments" icon="cash">
            Payments
          </PanelTitle>
        </div>
        {report.payments.length === 0 ? (
          <EmptyState icon="cash" detail="A quiet day: nothing to count.">
            No payments on this day.
          </EmptyState>
        ) : (
          <DataTable
            columns={paymentColumns}
            rows={report.payments}
            getRowKey={(p) => p.paymentId}
            minWidth={600}
            footer={
              <tr>
                <th scope="row">{paymentCount}</th>
                <td />
                <td className="num">
                  <Money amount={summary.grossCollected} />
                </td>
                <td />
              </tr>
            }
          />
        )}
      </section>

      <section className="panel panel-flush" aria-labelledby="report-reversals">
        <div className="panel-head">
          <PanelTitle
            id="report-reversals"
            icon="undo"
            danger
            hint="Reversals made on this day of payments taken at this branch, whatever day they were paid."
          >
            Reversals
          </PanelTitle>
        </div>
        {report.reversals.length === 0 ? (
          <div className="empty" style={{ padding: '24px 20px 28px' }}>
            <strong>{t('No reversals on this day.')}</strong>
          </div>
        ) : (
          <DataTable
            columns={reversalColumns}
            rows={report.reversals}
            getRowKey={(r) => r.reversalId}
            minWidth={900}
          />
        )}
      </section>
    </div>
  )
}

/** The A4 landscape paper version, shown only when printing (CollectionsPrint.dc.html). */
function PrintedReport({ report, printedAt }: { report: CollectionReport; printedAt: Date }) {
  const { summary } = report
  const t = useT()

  return (
    <div className="print-report print-only">
      <header className="pr-head">
        <div className="pr-brand">
          <span className="pr-mark">৳</span>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 1 }}>
            <span className="pr-eyebrow">
              {t('Fee & Due Ledger')} · {t('Daily collection report')}
            </span>
            <h1>
              {report.branchName} ({report.branchCode}) · {formatDay(report.date)}
            </h1>
          </div>
        </div>
        <div className="pr-meta">
          {t('Printed {at} (Dhaka time)', { at: formatDhakaDateTime(printedAt) })}
        </div>
      </header>
      <div className="pr-boxes">
        <div className="sbox">
          <span>{t('Payments')}</span>
          <b>{summary.paymentCount}</b>
        </div>
        <div className="sbox">
          <span>{t('Gross collected')}</span>
          <b>{formatTaka(summary.grossCollected)}</b>
        </div>
        <div className="sbox">
          <span>{t('Reversed ({n})', { n: summary.reversalCount })}</span>
          <b>{formatTaka(summary.totalReversed)}</b>
        </div>
        <div className="sbox is-net">
          <span>{t('Net cash')}</span>
          <b>{formatTaka(summary.netCash)}</b>
        </div>
      </div>
      {summary.byMethod && summary.byMethod.some((m) => m.method !== 'Cash') && (
        <p className="pr-methods">
          {summary.byMethod.map((m) => `${t(m.method)}: ${formatTaka(m.net)}`).join('  ·  ')}
        </p>
      )}
      <div className="pr-section">
        <h2 className="ph">{t('Payments')}</h2>
        <table className="pt">
          <thead>
            <tr>
              <th style={{ width: '16%' }}>{t('Receipt')}</th>
              <th style={{ width: '46%' }}>{t('Student')}</th>
              <th className="r" style={{ width: '16%' }}>
                {t('Amount')}
              </th>
              <th style={{ width: '22%' }}>{t('Received')}</th>
            </tr>
          </thead>
          <tbody>
            {report.payments.map((p) => (
              <tr key={p.paymentId}>
                <td className="m">{p.receiptNo}</td>
                <td>
                  {p.studentName} <span className="m sub">{p.registrationNo}</span>
                </td>
                <td className="r">{formatTaka(p.amount)}</td>
                <td>{formatDhakaDateTime(p.receivedAt)}</td>
              </tr>
            ))}
            {report.payments.length === 0 && (
              <tr>
                <td colSpan={4}>{t('No payments on this day.')}</td>
              </tr>
            )}
          </tbody>
          <tfoot>
            <tr>
              <th>
                {t(summary.paymentCount === 1 ? '{n} payment' : '{n} payments', {
                  n: summary.paymentCount,
                })}
              </th>
              <td />
              <td className="r">{formatTaka(summary.grossCollected)}</td>
              <td />
            </tr>
          </tfoot>
        </table>
      </div>
      <div className="pr-section">
        <div className="pr-section-head">
          <h2 className="ph">{t('Reversals')}</h2>
          <span>
            {t(
              'Reversals made on this day of payments taken at this branch, whatever day they were paid.',
            )}
          </span>
        </div>
        <table className="pt">
          <thead>
            <tr>
              <th style={{ width: '11%' }}>{t('Receipt')}</th>
              <th style={{ width: '20%' }}>{t('Student')}</th>
              <th className="r" style={{ width: '10%' }}>
                {t('Amount')}
              </th>
              <th style={{ width: '23%' }}>{t('Reason')}</th>
              <th style={{ width: '13%' }}>{t('Reversed')}</th>
              <th style={{ width: '13%' }}>{t('Originally paid')}</th>
              <th style={{ width: '10%' }}>{t('Reversed at')}</th>
            </tr>
          </thead>
          <tbody>
            {report.reversals.map((r) => (
              <tr key={r.reversalId}>
                <td className="m">{r.receiptNo}</td>
                <td>
                  {r.studentName} <span className="m sub">{r.registrationNo}</span>
                </td>
                <td className="r" style={{ fontWeight: 700 }}>
                  {formatTaka(-r.amount)}
                </td>
                <td>{r.reason}</td>
                <td>{formatDhakaDateTime(r.reversedAt)}</td>
                <td>{formatDhakaDateTime(r.paymentReceivedAt)}</td>
                <td>{r.reversingBranchName}</td>
              </tr>
            ))}
            {report.reversals.length === 0 && (
              <tr>
                <td colSpan={7}>{t('No reversals on this day.')}</td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
      <footer className="pr-foot">
        <span>{t('Cash counted:')} ৳ ______________</span>
        <span>{t('Cashier')} ______________________</span>
        <span>{t('Manager')} ______________________</span>
      </footer>
    </div>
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

/**
 * The day's net by payment method (EX-03), so the cash drawer is counted against Cash only and
 * bKash/Nagad/bank are matched against their statements. Hidden on an all-cash day.
 */
function MethodSplit({ summary }: { summary: CollectionReport['summary'] }) {
  const t = useT()
  const methods = summary.byMethod ?? []
  if (!methods.some((m) => m.method !== 'Cash')) return null
  return (
    <div className="method-split" role="group" aria-label={t('By payment method')}>
      <span className="method-split-title">{t('By payment method')}</span>
      <ul>
        {methods.map((m) => (
          <li key={m.method}>
            <span>{t(m.method)}</span>
            <b>
              <Money amount={m.net} />
            </b>
            <span className="cell-sub">
              {t(m.paymentCount === 1 ? '{n} payment' : '{n} payments', { n: m.paymentCount })}
              {m.reversed > 0 && <> · −{formatTaka(m.reversed)}</>}
            </span>
          </li>
        ))}
      </ul>
    </div>
  )
}
