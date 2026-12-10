import { BranchTable } from '@/features/branches/components/BranchTable'
import { CreateBranchForm } from '@/features/branches/components/CreateBranchForm'
import { PageHeader } from '@/shared/ui/feedback'

/** Branches, programs and course fees (FR-BR, FR-PG). Programs arrive in P2. */
export function SetupPage() {
  return (
    <>
      <PageHeader title="Setup" />
      <section className="panel" aria-labelledby="branches-heading">
        <h2 id="branches-heading">Branches</h2>
        <CreateBranchForm />
        <BranchTable />
      </section>
    </>
  )
}
