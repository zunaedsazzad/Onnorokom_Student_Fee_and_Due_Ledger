import { BranchTable } from '@/features/branches/components/BranchTable'
import { CreateBranchForm } from '@/features/branches/components/CreateBranchForm'
import { CreateProgramForm } from '@/features/programs/components/CreateProgramForm'
import { ProgramList } from '@/features/programs/components/ProgramList'
import { PageHeader } from '@/shared/ui/feedback'

/** Branches, programs and course fees (FR-BR-01..04, FR-PG-01..05). */
export function SetupPage() {
  return (
    <>
      <PageHeader title="Setup" />
      <section className="panel" aria-labelledby="branches-heading">
        <h2 id="branches-heading">Branches</h2>
        <CreateBranchForm />
        <BranchTable />
      </section>
      <section className="panel" aria-labelledby="programs-heading">
        <h2 id="programs-heading">Programs and course fees</h2>
        <p className="hint">
          A fee change applies to new admissions only. Students already admitted keep the fee they
          were admitted with.
        </p>
        <CreateProgramForm />
        <ProgramList />
      </section>
    </>
  )
}
