import { AuditLogView } from '@/features/audit/AuditLogView'
import { PageHeader } from '@/shared/ui/feedback'

/** Read-only audit log for HQ checks and disputes (EX-10). */
export function AuditLogPage() {
  return (
    <>
      <PageHeader
        title="Audit log"
        subtitle="Every record saved or changed, with old and new values. Nothing here can be edited."
      />
      <AuditLogView />
    </>
  )
}
