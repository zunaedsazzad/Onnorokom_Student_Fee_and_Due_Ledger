import { BranchTable } from '@/features/branches/components/BranchTable'
import { CashierSetup } from '@/features/branches/components/CashierSetup'
import { CreateBranchForm } from '@/features/branches/components/CreateBranchForm'
import { CreateProgramForm } from '@/features/programs/components/CreateProgramForm'
import { ProgramList } from '@/features/programs/components/ProgramList'
import { PageHeader, PanelTitle } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { useT } from '@/shared/i18n/lang'

/** Branches, their cashiers (EX-02), programs and course fees (FR-BR-01..04, FR-PG-01..05). */
export function SetupPage() {
  const t = useT()
  return (
    <>
      <PageHeader
        title="Setup"
        subtitle="Branches, programs and course fees. Used rarely, by a manager."
      />
      <div className="grid-2-even">
        <section className="panel panel-flush" aria-labelledby="branches-heading">
          <div className="panel-head">
            <PanelTitle id="branches-heading" icon="pin">
              Branches
            </PanelTitle>
          </div>
          <div className="panel-body">
            <CreateBranchForm />
          </div>
          <BranchTable />
        </section>
        <section
          className="panel"
          aria-labelledby="programs-heading"
          style={{ display: 'flex', flexDirection: 'column', gap: 18 }}
        >
          <PanelTitle id="programs-heading" icon="book">
            Programs and course fees
          </PanelTitle>
          <div className="callout callout-warn">
            <Icon name="info" />
            <p>
              {t(
                'A fee change applies to new admissions only. Students already admitted keep the fee they were admitted with.',
              )}
            </p>
          </div>
          <CreateProgramForm />
        </section>
      </div>
      <CashierSetup />
      <ProgramList />
    </>
  )
}
