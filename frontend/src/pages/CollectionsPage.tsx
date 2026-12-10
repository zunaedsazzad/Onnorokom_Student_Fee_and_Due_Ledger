import { RequireBranch } from '@/features/branches/RequireBranch'
import { CollectionReportView } from '@/features/reports/components/CollectionReportView'

export function CollectionsPage() {
  return (
    <section>
      <h1>দৈনিক collection</h1>
      <RequireBranch>{(branchId) => <CollectionReportView branchId={branchId} />}</RequireBranch>
    </section>
  )
}
