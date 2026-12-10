import { Link } from 'react-router'
import { Button } from '@/shared/ui/Button'
import { Money } from '@/shared/ui/Money'
import type { Admission } from '../types'
import { FeeBreakdownTable } from './FeeBreakdownTable'

/** What was saved: registration number and the course-wise breakdown (FR-AD-05, FR-AD-08). */
export function AdmissionResult({
  admission,
  onAdmitAnother,
}: {
  admission: Admission
  onAdmitAnother: () => void
}) {
  const { student, warnings } = admission
  return (
    <section className="panel admission-result" aria-label="Admission saved">
      {warnings.map((w) => (
        <p key={w.code} className="warning-banner" role="alert">
          {w.message}
        </p>
      ))}
      <h2>
        {student.name} — <span className="mono">{student.registrationNo}</span>
      </h2>
      <dl className="summary-list">
        <dt>Program</dt>
        <dd>{student.programName}</dd>
        <dt>Mobile</dt>
        <dd className="mono">{student.mobile}</dd>
        <dt>Branch</dt>
        <dd>{student.admissionBranchName}</dd>
        <dt>Discount</dt>
        <dd>{student.discountPercent}%</dd>
        <dt>Due now</dt>
        <dd>
          <Money amount={student.due} />
        </dd>
      </dl>
      <FeeBreakdownTable
        caption="Fees saved for this student"
        rows={student.courses.map((c) => ({ key: c.courseId, ...c }))}
        totals={student}
      />
      <div className="row-actions">
        <Link to={`/students/${student.id}`}>Open student details</Link>
        <Button variant="secondary" onClick={onAdmitAnother}>
          Admit another student
        </Button>
      </div>
    </section>
  )
}
