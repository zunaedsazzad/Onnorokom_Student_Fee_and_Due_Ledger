import { useParams } from 'react-router'
import { useStudentLedger } from '@/features/students/api'
import { StudentLedgerView } from '@/features/students/components/StudentLedgerView'
import { ReportSkeleton } from '@/shared/ui/feedback'
import { QueryState } from '@/shared/ui/QueryState'

export function StudentDetailPage() {
  const { studentId = '' } = useParams()
  const ledger = useStudentLedger(studentId)
  return (
    <QueryState query={ledger} loading={<ReportSkeleton label="Loading student…" />}>
      {(data) => <StudentLedgerView ledger={data} />}
    </QueryState>
  )
}
