import { useState } from 'react'
import { Link } from 'react-router'
import { useSelectedBranch } from '@/features/branches/BranchContext'
import { RequireBranch } from '@/features/branches/RequireBranch'
import { PaymentForm } from '@/features/payments/components/PaymentForm'
import { ReverseDialog } from '@/features/payments/components/ReverseDialog'
import { Button } from '@/shared/ui/Button'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { Money } from '@/shared/ui/Money'
import type { LedgerPayment, LedgerReversal, StudentLedger } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'

const basePaymentColumns: Column<LedgerPayment>[] = [
  {
    key: 'receipt',
    header: 'Receipt',
    render: (p) => (
      <Link className="mono" to={`/receipts/${p.id}`} title="Open the printable receipt">
        {p.receiptNo}
      </Link>
    ),
  },
  { key: 'amount', header: 'Amount', align: 'right', render: (p) => <Money amount={p.amount} /> },
  { key: 'receivedAt', header: 'Received', render: (p) => <DateTime value={p.receivedAt} /> },
  { key: 'branch', header: 'Branch', render: (p) => p.branchName },
  {
    key: 'status',
    header: 'Status',
    render: (p) => (
      <span className={p.status === 'Reversed' ? 'badge badge-reversed' : 'badge badge-active'}>
        {p.status}
      </span>
    ),
  },
]

const reversalColumns: Column<LedgerReversal>[] = [
  {
    key: 'receipt',
    header: 'Original receipt',
    render: (r) => <span className="mono">{r.receiptNo}</span>,
  },
  { key: 'amount', header: 'Amount', align: 'right', render: (r) => <Money amount={r.amount} /> },
  { key: 'reason', header: 'Reason', render: (r) => r.reason },
  { key: 'reversedAt', header: 'Reversed', render: (r) => <DateTime value={r.reversedAt} /> },
  { key: 'branch', header: 'Reversing branch', render: (r) => r.reversingBranchName },
]

/** The student's ledger: summary, fee snapshot, payments and reversals (FR-SD-01..03). */
export function StudentLedgerView({ ledger }: { ledger: StudentLedger }) {
  const { student, payments, reversals } = ledger
  const { branchId } = useSelectedBranch()
  const [reversing, setReversing] = useState<LedgerPayment | null>(null)

  // FR-SD-05: each active payment gets a Reverse button; it needs a branch for the audit trail.
  const paymentColumns: Column<LedgerPayment>[] = [
    ...basePaymentColumns,
    {
      key: 'actions',
      header: <span className="visually-hidden">Actions</span>,
      render: (p) =>
        p.status === 'Active' && (
          <Button
            variant="secondary"
            className="btn-small"
            disabled={!branchId}
            title={branchId ? undefined : 'Choose a branch first'}
            aria-label={`Reverse receipt ${p.receiptNo}`}
            onClick={() => setReversing(p)}
          >
            Reverse
          </Button>
        ),
    },
  ]
  return (
    <>
      <header className="page-header">
        <div>
          <h1>{student.name}</h1>
          <p className="hint">
            <span className="mono">{student.registrationNo}</span> · {student.programName} ·{' '}
            <span className="mono">{student.mobile}</span> · admitted at{' '}
            {student.admissionBranchName}, <DateTime value={student.admittedAt} />
          </p>
        </div>
        <Link to="/students">← All students</Link>
      </header>

      <section aria-label="Balance">
        <dl className="summary-cards">
          <div className="summary-card">
            <dt>Payable</dt>
            <dd>
              <Money amount={student.totalPayable} />
            </dd>
          </div>
          <div className="summary-card">
            <dt>Paid</dt>
            <dd>
              <Money amount={student.paidAmount} />
            </dd>
          </div>
          <div className={student.due > 0 ? 'summary-card summary-card-due' : 'summary-card'}>
            <dt>Due</dt>
            <dd>
              <Money amount={student.due} />
            </dd>
          </div>
        </dl>
      </section>

      <RequireBranch>
        {(branchId) => <PaymentForm studentId={student.id} due={student.due} branchId={branchId} />}
      </RequireBranch>

      <section className="panel" aria-labelledby="ledger-courses">
        <h2 id="ledger-courses">Courses</h2>
        <FeeBreakdownTable
          caption={`Fees fixed at admission · discount ${student.discountPercent}%`}
          rows={student.courses.map((c) => ({ key: c.courseId, ...c }))}
          totals={student}
        />
      </section>

      <section className="panel" aria-labelledby="ledger-payments">
        <h2 id="ledger-payments">Payments</h2>
        <DataTable
          columns={paymentColumns}
          rows={payments}
          getRowKey={(p) => p.id}
          emptyMessage="No payments yet."
        />
        {branchId && (
          <ReverseDialog
            payment={reversing}
            branchId={branchId}
            onClose={() => setReversing(null)}
          />
        )}
      </section>

      <section className="panel" aria-labelledby="ledger-reversals">
        <h2 id="ledger-reversals">Reversals</h2>
        <DataTable
          columns={reversalColumns}
          rows={reversals}
          getRowKey={(r) => r.id}
          emptyMessage="No reversals."
        />
      </section>
    </>
  )
}
