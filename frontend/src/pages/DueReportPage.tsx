import { RequireBranch } from '@/features/branches/RequireBranch'
import { DueReportView } from '@/features/reports/components/DueReportView'

export function DueReportPage() {
  return (
    <section>
      <h1>Branch due report</h1>
      <RequireBranch>{(branchId) => <DueReportView branchId={branchId} />}</RequireBranch>
    </section>
  )
}
