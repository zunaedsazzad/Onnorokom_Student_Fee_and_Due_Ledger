import { useState } from 'react'
import { Link } from 'react-router'
import { useSelectedBranch } from '@/features/branches/BranchContext'
import { RequireBranch } from '@/features/branches/RequireBranch'
import { PaymentForm } from '@/features/payments/components/PaymentForm'
import { ReverseDialog } from '@/features/payments/components/ReverseDialog'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { PanelTitle } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import type { LedgerPayment, LedgerReversal, StudentLedger } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'
import { getLang, translate, useT } from '@/shared/i18n/lang'
import { T } from '@/shared/i18n/T'

const basePaymentColumns: Column<LedgerPayment>[] = [
  {
    key: 'receipt',
    header: 'Receipt',
    width: '16%',
    render: (p) => (
      <Link
        className="mono receipt-link"
        to={`/receipts/${p.id}`}
        title={translate('Open the printable receipt', getLang())}
      >
        {p.receiptNo}
      </Link>
    ),
  },
  {
    key: 'amount',
    header: 'Amount',
    align: 'right',
    width: '14%',
    render: (p) => (
      <span style={{ fontWeight: 600 }}>
        <Money amount={p.amount} />
      </span>
    ),
  },
  {
    // EX-03: method, with the provider's transaction id under it.
    key: 'method',
    header: 'Paid by',
    width: '14%',
    render: (p) => (
      <>
        {translate(p.method ?? 'Cash', getLang())}
        {p.transactionId && <div className="cell-sub mono">{p.transactionId}</div>}
      </>
    ),
  },
  {
    key: 'receivedAt',
    header: 'Received',
    width: '18%',
    render: (p) => <DateTime value={p.receivedAt} />,
  },
  {
    key: 'branch',
    header: 'Branch',
    width: '14%',
    render: (p) => (
      <>
        {p.branchName}
        {p.cashierName && <div className="cell-sub">{p.cashierName}</div>}
      </>
    ),
  },
  {
    key: 'status',
    header: 'Status',
    width: '14%',
    render: (p) =>
      p.status === 'Reversed' ? (
        <span className="badge badge-reversed">
          <Icon name="close" size={12} strokeWidth={3} />
          <T>Reversed</T>
        </span>
      ) : (
        <span className="badge badge-active">
          <span className="dot" />
          <T>Active</T>
        </span>
      ),
  },
]

const reversalColumns: Column<LedgerReversal>[] = [
  {
    key: 'receipt',
    header: 'Original receipt',
    width: '17%',
    render: (r) => (
      <span className="mono" style={{ fontWeight: 600 }}>
        {r.receiptNo}
      </span>
    ),
  },
  {
    key: 'amount',
    header: 'Amount',
    align: 'right',
    width: '13%',
    render: (r) => <Money amount={-r.amount} />,
  },
  { key: 'reason', header: 'Reason', width: '30%', render: (r) => r.reason },
  {
    key: 'reversedAt',
    header: 'Reversed',
    width: '22%',
    render: (r) => <DateTime value={r.reversedAt} />,
  },
  {
    key: 'branch',
    header: 'Reversing branch',
    width: '18%',
    render: (r) => (
      <>
        {r.reversingBranchName}
        {r.cashierName && <div className="cell-sub">{r.cashierName}</div>}
      </>
    ),
  },
]

/** The student's ledger: summary, fee snapshot, payments and reversals (FR-SD-01..03). */
export function StudentLedgerView({ ledger }: { ledger: StudentLedger }) {
  const { student, payments, reversals } = ledger
  const { branchId } = useSelectedBranch()
  const [reversing, setReversing] = useState<LedgerPayment | null>(null)
  const t = useT()
  const pct =
    student.totalPayable > 0 ? Math.round((student.paidAmount / student.totalPayable) * 100) : 100

  // FR-SD-05: each active payment gets a Reverse button; it needs a branch for the audit trail.
  const paymentColumns: Column<LedgerPayment>[] = [
    ...basePaymentColumns,
    {
      key: 'actions',
      header: <span className="sr-only">Actions</span>,
      align: 'right',
      width: '18%',
      render: (p) =>
        p.status === 'Active' && (
          <Button
            variant="secondary"
            size="small"
            disabled={!branchId}
            title={branchId ? undefined : t('Choose a branch first')}
            aria-label={t('Reverse receipt {no}', { no: p.receiptNo })}
            onClick={() => setReversing(p)}
          >
            {branchId && <Icon name="undo" size={14} strokeWidth={2.2} />}
            {t('Reverse')}
          </Button>
        ),
    },
  ]

  return (
    <>
      <header className="page-head">
        <div className="page-head-text">
          <h1>{student.name}</h1>
          <p className="subline">
            <span className="mono reg">{student.registrationNo}</span>
            <span className="sep">·</span>
            <span>{student.programName}</span>
            <span className="sep">·</span>
            <span className="mono">{student.mobile}</span>
            <span className="sep">·</span>
            <span>
              {t('admitted at {branch},', { branch: student.admissionBranchName })}{' '}
              <DateTime value={student.admittedAt} />
            </span>
          </p>
        </div>
        <div className="page-actions">
          <Link className="btn btn-secondary" to="/students">
            {t('← All students')}
          </Link>
        </div>
      </header>

      <section aria-label={t('Balance')}>
        <dl className="cards">
          <div className="card">
            <dt>{t('Payable')}</dt>
            <dd>
              <Money amount={student.totalPayable} />
            </dd>
            <span className="card-sub">
              {t('Fixed at admission · discount {pct}%', { pct: student.discountPercent })}
            </span>
          </div>
          <div className="card">
            <dt>{t('Paid')}</dt>
            <dd className="money-paid">
              <Money amount={student.paidAmount} />
            </dd>
            <div
              className="meter"
              role="img"
              aria-label={t('{pct}% of payable collected', { pct })}
              style={{ marginTop: 4 }}
            >
              <span style={{ width: `${pct}%` }} />
            </div>
            <span className="card-sub">{t('{pct}% of payable collected', { pct })}</span>
          </div>
          <div className={student.due > 0 ? 'card card-wide card-due' : 'card card-wide card-net'}>
            <dt>
              <Icon name={student.due > 0 ? 'warning' : 'check'} size={16} strokeWidth={2.2} />
              {t('Due')}
            </dt>
            <dd>
              <Money amount={student.due} />
            </dd>
            <span className="card-sub">
              {t(student.due > 0 ? 'Still to collect' : 'Nothing left to collect')}
            </span>
          </div>
        </dl>
      </section>

      <div className="grid-2">
        <section className="panel panel-pay" aria-labelledby="take-payment">
          <div className="panel-head">
            <div className="panel-title">
              <span className="title-icon">
                <Icon name="cash" />
              </span>
              <h2 id="take-payment" className="bn">
                টাকা নাও
              </h2>
            </div>
          </div>
          <RequireBranch compact why="It decides which receipt series this payment uses.">
            {(branchId) => (
              <PaymentForm
                studentId={student.id}
                due={student.due}
                totalPayable={student.totalPayable}
                branchId={branchId}
              />
            )}
          </RequireBranch>
        </section>

        <section className="panel panel-flush" aria-labelledby="ledger-courses">
          <div className="panel-head">
            <PanelTitle id="ledger-courses" icon="book">
              Courses
            </PanelTitle>
          </div>
          <FeeBreakdownTable
            caption={t('Fees fixed at admission · discount {pct}%', {
              pct: student.discountPercent,
            })}
            rows={student.courses.map((c) => ({ key: c.courseId, ...c }))}
            totals={student}
          />
        </section>
      </div>

      <section className="panel panel-flush" aria-labelledby="ledger-payments">
        <div className="panel-head">
          <PanelTitle id="ledger-payments" icon="receipt">
            Payments
          </PanelTitle>
          {payments.length > 0 && (
            <span className="hint">Click a receipt number to print it again.</span>
          )}
        </div>
        <DataTable
          columns={paymentColumns}
          rows={payments}
          getRowKey={(p) => p.id}
          rowClassName={(p) => (p.status === 'Reversed' ? 'row-reversed' : undefined)}
          emptyMessage="No payments yet."
          minWidth={640}
        />
        {branchId && (
          <ReverseDialog
            payment={reversing}
            branchId={branchId}
            onClose={() => setReversing(null)}
          />
        )}
      </section>

      <section className="panel panel-flush" aria-labelledby="ledger-reversals">
        <div className="panel-head">
          <PanelTitle id="ledger-reversals" icon="undo" danger>
            Reversals
          </PanelTitle>
        </div>
        <DataTable
          columns={reversalColumns}
          rows={reversals}
          getRowKey={(r) => r.id}
          emptyMessage="No reversals."
          minWidth={640}
        />
      </section>
    </>
  )
}
