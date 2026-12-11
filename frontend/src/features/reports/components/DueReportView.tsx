import { Link, useNavigate, useSearchParams } from 'react-router'
import { formatTaka } from '@/shared/lib/money'
import { dhakaDate } from '@/shared/lib/time'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { EmptyState, PanelTitle, ReportSkeleton } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { dueReportCsvUrl, useDueReport } from '../api'
import type { DueReport, DueReportRow } from '../types'
import { useT } from '@/shared/i18n/lang'

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/

const percent = (paid: number, payable: number) =>
  payable > 0 ? Math.round((paid / payable) * 100) : 100

/** FR-DR-05: the students behind a row, filtered to this branch, program and due > 0. */
const studentsUrl = (branchId: string, programId: string) =>
  `/students?${new URLSearchParams({ branchId, programId, hasDue: 'true' })}`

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
  const t = useT()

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

  return (
    <div className="stack">
      <div className="toolbar">
        <div className="field">
          <label className="label" htmlFor="due-as-of">
            {t('As of the end of (Dhaka)')}
          </label>
          <input
            id="due-as-of"
            className="input"
            type="date"
            value={asOf ?? ''}
            max={today}
            style={{ width: 200 }}
            onChange={(event) => setAsOf(event.target.value || undefined)}
          />
        </div>
        {asOf && (
          <Button variant="secondary" onClick={() => setAsOf(undefined)}>
            {t('Show current')}
          </Button>
        )}
        <a
          className="btn btn-secondary toolbar-end"
          href={dueReportCsvUrl(branchId, asOf)}
          download
        >
          <Icon name="download" />
          {t('Download CSV')}
        </a>
      </div>
      <QueryState query={report} loading={<ReportSkeleton label="Loading due report…" />}>
        {(data) => (
          <ReportBody
            report={data}
            branchId={branchId}
            onRowClick={(row) => void navigate(studentsUrl(branchId, row.programId))}
          />
        )}
      </QueryState>
    </div>
  )
}

function ReportBody({
  report,
  branchId,
  onRowClick,
}: {
  report: DueReport
  branchId: string
  onRowClick: (row: DueReportRow) => void
}) {
  const { totals } = report
  const pct = percent(totals.paid, totals.payable)
  const t = useT()

  const columns: Column<DueReportRow>[] = [
    {
      key: 'program',
      header: 'Program',
      width: '29%',
      render: (r) => {
        const rowPct = percent(r.paid, r.payable)
        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            <span className="prog-name">{r.name}</span>
            <span className="prog-meter">
              <span
                className="mini-meter"
                style={{ width: 120 }}
                role="img"
                aria-label={t('{pct}% collected', { pct: rowPct })}
              >
                <span style={{ width: `${rowPct}%` }} />
              </span>
              <span className="cell-sub" style={{ display: 'inline' }}>
                {t('{pct}% collected', { pct: rowPct })}
              </span>
            </span>
          </div>
        )
      },
    },
    { key: 'students', header: 'Students', align: 'right', width: '9%', render: (r) => r.students },
    {
      key: 'payable',
      header: 'Payable',
      align: 'right',
      width: '13%',
      render: (r) => <Money amount={r.payable} />,
    },
    {
      key: 'paid',
      header: 'Paid',
      align: 'right',
      width: '13%',
      render: (r) => <Money amount={r.paid} tone="paid" />,
    },
    {
      key: 'due',
      header: 'Due',
      align: 'right',
      width: '13%',
      render: (r) => <Money amount={r.due} tone="due" />,
    },
    {
      key: 'withDue',
      header: 'Students with due',
      align: 'right',
      width: '11%',
      render: (r) => (
        <span className="badge badge-hist" style={{ fontVariantNumeric: 'tabular-nums' }}>
          {r.studentsWithDue}
        </span>
      ),
    },
    {
      key: 'open',
      header: <span className="sr-only">{t('Open')}</span>,
      align: 'right',
      width: '12%',
      render: (r) => (
        <Link
          className="view-link"
          to={studentsUrl(branchId, r.programId)}
          onClick={(e) => e.stopPropagation()}
          aria-label={t('View students of {program}', { program: r.name })}
        >
          {t('View students')}
          <Icon name="chevronRight" size={16} strokeWidth={2.4} />
        </Link>
      ),
    },
  ]

  return (
    <>
      <div className={report.asOf ? 'report-head is-hist' : 'report-head'}>
        <div className="report-head-text">
          <span className="eyebrow">{t('Branch due report')}</span>
          <h2 style={{ fontSize: 20 }}>
            <span>
              {report.branchName} ({report.branchCode})
            </span>{' '}
            · {report.asOf ? t('as of the end of {date}', { date: report.asOf }) : t('now')} ·{' '}
            {t('students admitted here, payments taken at any branch')}
          </h2>
        </div>
        {report.asOf ? (
          <span
            className="badge badge-hist"
            style={{ fontSize: 13.5, padding: '3px 12px 3px 9px' }}
          >
            <Icon name="clock" size={14} strokeWidth={2.4} />
            {t('Historical')}
          </span>
        ) : (
          <span className="badge badge-live">
            <span className="dot" />
            {t('Live')}
          </span>
        )}
      </div>

      <section aria-label={t('Totals')}>
        <dl className="cards">
          <div className="card">
            <dt>{t('Students')}</dt>
            <dd>{totals.students}</dd>
            <span className="card-sub">{t('admitted here')}</span>
          </div>
          <div className="card">
            <dt>{t('Payable')}</dt>
            <dd>
              <Money amount={totals.payable} />
            </dd>
            <span className="card-sub">{t('after discounts')}</span>
          </div>
          <div className="card">
            <dt>{t('Paid')}</dt>
            <dd className="money-paid">
              <Money amount={totals.paid} />
            </dd>
            <span className="card-sub">{t('at any branch')}</span>
          </div>
          <div className={totals.due > 0 ? 'card card-due' : 'card'}>
            <dt>
              {totals.due > 0 && <Icon name="warning" size={15} strokeWidth={2.2} />}
              {t('Due ({n} students)', { n: totals.studentsWithDue })}
            </dt>
            <dd>
              <Money amount={totals.due} />
            </dd>
            <span className="card-sub">{t('still to collect')}</span>
          </div>
        </dl>
      </section>

      {report.programs.length > 0 && (
        <div className="panel meter-panel">
          <div className="meter-legend">
            <span style={{ color: 'var(--text)', fontWeight: 700 }}>
              {t('{pct}% collected', { pct })}
            </span>
            <span>
              <span className="money-paid">
                {t('{amount} paid', { amount: formatTaka(totals.paid) })}
              </span>{' '}
              ·{' '}
              <span className="money-due" style={{ fontWeight: 600 }}>
                {t('{amount} due', { amount: formatTaka(totals.due) })}
              </span>
            </span>
          </div>
          <div className="meter" role="img" aria-label={t('{pct}% of payable collected', { pct })}>
            <span style={{ width: `${pct}%` }} />
          </div>
        </div>
      )}

      <section className="panel panel-flush" aria-labelledby="due-programs">
        <div className="panel-head">
          <PanelTitle
            id="due-programs"
            icon="book"
            hint={t(
              report.asOf
                ? 'Click a program to see its students who still owe money (the list shows their due today).'
                : 'Click a program to see its students who still owe money.',
            )}
          >
            By program
          </PanelTitle>
        </div>
        {report.programs.length === 0 ? (
          <EmptyState
            icon="users"
            action={
              <Link className="btn btn-secondary" to="/admission">
                <span className="bn">ভর্তি</span> →
              </Link>
            }
          >
            No students admitted at this branch yet.
          </EmptyState>
        ) : (
          <DataTable
            columns={columns}
            rows={report.programs}
            getRowKey={(r) => r.programId}
            onRowClick={onRowClick}
            minWidth={820}
            footer={
              <tr>
                <th scope="row">{t('Total')}</th>
                <td className="num">{totals.students}</td>
                <td className="num">
                  <Money amount={totals.payable} />
                </td>
                <td className="num">
                  <Money amount={totals.paid} />
                </td>
                <td className="num" style={{ color: 'var(--due)' }}>
                  <Money amount={totals.due} />
                </td>
                <td className="num">{totals.studentsWithDue}</td>
                <td />
              </tr>
            }
          />
        )}
      </section>
    </>
  )
}
