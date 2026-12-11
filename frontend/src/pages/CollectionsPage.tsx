import { RequireBranch } from '@/features/branches/RequireBranch'
import { CollectionReportView } from '@/features/reports/components/CollectionReportView'
import { PageHeader } from '@/shared/ui/feedback'
import { useT } from '@/shared/i18n/lang'

export function CollectionsPage() {
  const t = useT()
  return (
    <>
      <div className="screen-only">
        <PageHeader
          title={
            <>
              <span className="bn">দৈনিক</span> {t('collection')}
            </>
          }
          subtitle="End-of-day cash for counting the drawer and handing over to accounts."
        />
      </div>
      <RequireBranch why="The report shows that branch’s cash.">
        {(branchId) => <CollectionReportView branchId={branchId} />}
      </RequireBranch>
    </>
  )
}
