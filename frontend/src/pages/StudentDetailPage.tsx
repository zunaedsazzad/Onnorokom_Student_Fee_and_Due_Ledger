import { useParams } from 'react-router'
import { useStudentLedger } from '@/features/students/api'
import { StudentLedgerView } from '@/features/students/components/StudentLedgerView'
import { QueryState } from '@/shared/ui/QueryState'

export function StudentDetailPage() {
  const { studentId = '' } = useParams()
  const ledger = useStudentLedger(studentId)
  return (
    <section>
      <QueryState query={ledger} loadingLabel="Loading student…">
        {(data) => <StudentLedgerView ledger={data} />}
      </QueryState>
    </section>
  )
}
