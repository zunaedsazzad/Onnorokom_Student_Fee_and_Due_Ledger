import { useParams } from 'react-router'

export function StudentDetailPage() {
  const { studentId } = useParams()
  return (
    <section>
      <h1>Student details</h1>
      <p className="hint">Ledger, payments and reversals for student {studentId} go here.</p>
    </section>
  )
}
