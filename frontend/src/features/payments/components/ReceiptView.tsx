import { Link } from 'react-router'
import { takaInWords, takaInWordsBn } from '@/shared/lib/takaWords'
import { Button } from '@/shared/ui/Button'
import { DateTime } from '@/shared/ui/DateTime'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import type { Receipt } from '../types'
import { ReceiptQr } from './ReceiptQr'
import { useLang, useT } from '@/shared/i18n/lang'

/**
 * A printable money receipt from Onnorokom Edtech on A5 paper, in the panel's green and orange
 * (FR-RC-05). The colours print as shown (`print-color-adjust: exact`).
 */
export function ReceiptView({ receipt }: { receipt: Receipt }) {
  const reversed = receipt.status === 'Reversed'
  const { lang } = useLang()
  const t = useT()
  return (
    <>
      <div className="page-head no-print">
        <Link className="btn btn-secondary" to={`/students/${receipt.studentId}`}>
          ← Back to {receipt.studentName}
        </Link>
        <div className="page-actions">
          <span className="hint">{t('Prints on A5 portrait.')}</span>
          <Button onClick={() => window.print()}>
            <Icon name="printer" />
            {t('Print receipt')}
          </Button>
        </div>
      </div>
      <div className="paper-stage">
        <div className="paper-sheet">
          <article className="receipt paper print-receipt" aria-labelledby="receipt-title">
            <header className="rc-head">
              <div className="rc-brand">
                <span className="rc-mark" aria-hidden="true">
                  অ
                </span>
                <div className="rc-org">
                  <strong>{t('Onnorokom Edtech')}</strong>
                  <p className="rc-sub">
                    {t('Fee & Due Ledger')} ·{' '}
                    {t('{branch} branch ({code})', {
                      branch: receipt.branchName,
                      code: receipt.branchCode,
                    })}
                  </p>
                </div>
              </div>
              <div className="rc-title">
                <h1 id="receipt-title">{t('Money receipt')}</h1>
                <div className="rc-no">
                  <span className="rc-label">{t('Receipt no.')}</span>
                  <span className="mono">{receipt.receiptNo}</span>
                </div>
              </div>
            </header>
            <div className="rc-stripe" aria-hidden="true" />

            <div className="rc-body">
              {reversed && (
                <p className="rc-reversed" role="note">
                  <Icon name="close" size={18} strokeWidth={2.6} />
                  {t('This payment was reversed. The receipt number stays retired.')}
                </p>
              )}

              <div className={reversed ? 'rc-amount is-reversed' : 'rc-amount'}>
                <div className="rc-amount-text">
                  <span className="rc-label">{t('Amount received')}</span>
                  <span className="rc-words">
                    {lang === 'bn' ? takaInWordsBn(receipt.amount) : takaInWords(receipt.amount)}
                  </span>
                </div>
                <Money amount={receipt.amount} />
              </div>

              <dl className="rc-fields">
                <div className="rc-wide rc-student">
                  <dt className="rc-label">{t('Student')}</dt>
                  <dd className="rc-val">{receipt.studentName}</dd>
                </div>
                <div>
                  <dt className="rc-label">{t('Registration no.')}</dt>
                  <dd className="rc-val mono">{receipt.registrationNo}</dd>
                </div>
                <div>
                  <dt className="rc-label">{t('Branch')}</dt>
                  <dd className="rc-val">
                    {receipt.branchName} ({receipt.branchCode})
                  </dd>
                </div>
                <div className="rc-wide">
                  <dt className="rc-label">{t('Program')}</dt>
                  <dd className="rc-val">{receipt.programName}</dd>
                </div>
                {/* EX-03: how it was paid; the transaction id sits beside it for mobile, card or bank. */}
                <div className={receipt.transactionId ? 'rc-left' : 'rc-wide'}>
                  <dt className="rc-label">{t('Paid by')}</dt>
                  <dd className="rc-val">{t(receipt.method ?? 'Cash')}</dd>
                </div>
                {receipt.transactionId && (
                  <div>
                    <dt className="rc-label">{t('Transaction id')}</dt>
                    <dd className="rc-val mono">{receipt.transactionId}</dd>
                  </div>
                )}
                <div className="rc-wide">
                  <dt className="rc-label">{t('Received')}</dt>
                  <dd className="rc-val">
                    <DateTime value={receipt.receivedAt} /> {t('(Dhaka time)')}
                  </dd>
                </div>
              </dl>

              <div className={receipt.dueAfter === 0 ? 'rc-due is-clear' : 'rc-due'}>
                <span className="rc-label">{t('Due after this payment')}</span>
                <Money amount={receipt.dueAfter} />
              </div>
            </div>

            <footer className="rc-foot">
              <div className="rc-foot-row">
                {/* EX-05: scan to open this receipt's live record. */}
                <div className="rc-verify">
                  <ReceiptQr paymentId={receipt.paymentId} receiptNo={receipt.receiptNo} />
                  <p>
                    {t(
                      'Computer-generated receipt. Check the receipt number before you leave the desk.',
                    )}{' '}
                    {t('Scan the code to check it online.')}
                  </p>
                </div>
                {/* EX-02: the named cashier replaces the blank line when the branch keeps a list. */}
                <span className="rc-sign">
                  {t('Received by:')}{' '}
                  {receipt.cashierName ? <b>{receipt.cashierName}</b> : '____________________'}
                </span>
              </div>
              <div className="rc-band">
                <span>{t('Onnorokom Edtech')}</span>
                <span>{t('Thank you for learning with us.')}</span>
              </div>
            </footer>

            {reversed && (
              <div className="rc-stamp" aria-hidden="true">
                {t('REVERSED')}
              </div>
            )}
          </article>
        </div>
      </div>
    </>
  )
}
