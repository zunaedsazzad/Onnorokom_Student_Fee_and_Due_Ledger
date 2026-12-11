import { RequireBranch } from '@/features/branches/RequireBranch'
import { DueReportView } from '@/features/reports/components/DueReportView'
import { PageHeader } from '@/shared/ui/feedback'

export function DueReportPage() {
  return (
    <>
      <PageHeader
        title="Branch due report"
        subtitle="What students admitted here still owe, by program."
      />
      <RequireBranch why="The report covers students admitted at that branch.">
        {(branchId) => <DueReportView branchId={branchId} />}
      </RequireBranch>
    </>
  )
}
