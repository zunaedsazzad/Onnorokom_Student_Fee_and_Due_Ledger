import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '@/shared/ui/Button'
import { Icon } from '@/shared/ui/Icon'
import { Money } from '@/shared/ui/Money'
import type { Admission } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'
import { useT } from '@/shared/i18n/lang'

/** What was saved: registration number and the course-wise breakdown (FR-AD-05, FR-AD-08). */
export function AdmissionResult({
  admission,
  branchCode,
  onAdmitAnother,
}: {
  admission: Admission
  branchCode?: string
  onAdmitAnother: () => void
}) {
  const { student, warnings } = admission
  const [copied, setCopied] = useState(false)
  const t = useT()

  const copy = () => {
    void navigator.clipboard
      ?.writeText(student.registrationNo)
      .then(() => setCopied(true))
      .catch(() => undefined)
  }

  return (
    <section className="panel admission-result" aria-label={t('Admission saved')}>
      {warnings.map((w) => (
        <div key={w.code} className="callout callout-warn" role="alert">
          <Icon name="warning" />
          <p>{t(w.message)}</p>
        </div>
      ))}
      <div className="result-head">
        <span className="result-tick">
          <Icon name="check" size={24} strokeWidth={2.6} />
        </span>
        <h2>
          {student.name} — <span className="mono reg-big">{student.registrationNo}</span>
        </h2>
        <Button variant="secondary" onClick={copy}>
          <Icon name={copied ? 'check' : 'copy'} />
          {t(copied ? 'Copied' : 'Copy')}
        </Button>
      </div>
      <p className="muted" style={{ marginTop: -10 }}>
        {t('Registration number. The student writes this down.')}
      </p>
      <dl className="sum-list">
        <div>
          <dt>{t('Program')}</dt>
          <dd>{student.programName}</dd>
        </div>
        <div>
          <dt>{t('Mobile')}</dt>
          <dd className="mono">{student.mobile}</dd>
        </div>
        <div>
          <dt>{t('Branch')}</dt>
          <dd>
            {student.admissionBranchName}
            {branchCode && ` (${branchCode})`}
          </dd>
        </div>
        <div>
          <dt>{t('Discount')}</dt>
          <dd>{student.discountPercent}%</dd>
        </div>
        <div>
          <dt>{t('Due now')}</dt>
          <dd className="money-due" style={{ fontSize: 22 }}>
            <Money amount={student.due} />
          </dd>
        </div>
      </dl>
      <div className="panel panel-flush" style={{ boxShadow: 'none' }}>
        <div style={{ paddingTop: 14 }}>
          <FeeBreakdownTable
            caption="Fees saved for this student"
            rows={student.courses.map((c) => ({ key: c.courseId, ...c }))}
            totals={student}
            compact={false}
          />
        </div>
      </div>
      <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
        <Link
          className="btn btn-pay"
          to={`/students/${student.id}#pay`}
          style={{ fontFamily: 'var(--font)', fontSize: 16 }}
        >
          {t('Add payment')}
        </Link>
        <Button variant="secondary" style={{ minHeight: 56 }} onClick={onAdmitAnother}>
          {t('Admit another student')}
        </Button>
      </div>
    </section>
  )
}
