import { Link } from 'react-router'
import { Button } from '@/shared/ui/Button'
import { DateTime } from '@/shared/ui/DateTime'
import { Money } from '@/shared/ui/Money'
import type { Receipt } from '../types'

/** A printable money receipt, sized for A5 by the print styles (FR-RC-05). */
export function ReceiptView({ receipt }: { receipt: Receipt }) {
  return (
    <>
      <div className="receipt-actions no-print">
        <Link to={`/students/${receipt.studentId}`}>← Back to {receipt.studentName}</Link>
        <Button onClick={() => window.print()}>Print receipt</Button>
      </div>

      <article className="receipt" aria-labelledby="receipt-title">
        <header className="receipt-header">
          <h1 id="receipt-title">Money receipt</h1>
          <p>
            Fee &amp; Due Ledger · {receipt.branchName} branch ({receipt.branchCode})
          </p>
        </header>

        <dl className="receipt-fields">
          <div>
            <dt>Receipt no.</dt>
            <dd className="mono">{receipt.receiptNo}</dd>
          </div>
          <div>
            <dt>Received</dt>
            <dd>
              <DateTime value={receipt.receivedAt} /> (Dhaka time)
            </dd>
          </div>
          <div>
            <dt>Student</dt>
            <dd>{receipt.studentName}</dd>
          </div>
          <div>
            <dt>Registration no.</dt>
            <dd className="mono">{receipt.registrationNo}</dd>
          </div>
          <div>
            <dt>Program</dt>
            <dd>{receipt.programName}</dd>
          </div>
          <div>
            <dt>Branch</dt>
            <dd>
              {receipt.branchName} ({receipt.branchCode})
            </dd>
          </div>
          <div className="receipt-amount">
            <dt>Amount received</dt>
            <dd>
              <Money amount={receipt.amount} />
            </dd>
          </div>
          <div>
            <dt>Due after this payment</dt>
            <dd>
              <Money amount={receipt.dueAfter} />
            </dd>
          </div>
        </dl>

        {receipt.status === 'Reversed' && (
          <p className="receipt-reversed" role="note">
            This payment was reversed. The receipt number stays retired.
          </p>
        )}

        <footer className="receipt-footer">
          <span>Received by: ____________________</span>
        </footer>
      </article>
    </>
  )
}
