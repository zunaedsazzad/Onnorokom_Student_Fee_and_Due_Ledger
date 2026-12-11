import { useState } from 'react'
import { useBranches } from '@/features/branches/api'
import { useSelectedBranch } from '@/features/branches/BranchContext'
import { RequireBranch } from '@/features/branches/RequireBranch'
import { AdmissionForm } from '@/features/students/components/AdmissionForm'
import { AdmissionResult } from '@/features/students/components/AdmissionResult'
import type { Admission } from '@/features/students/types'
import { PageHeader } from '@/shared/ui/feedback'
import { useLang, useT } from '@/shared/i18n/lang'

export function AdmissionPage() {
  const [admission, setAdmission] = useState<Admission | null>(null)
  const { branchId } = useSelectedBranch()
  const branch = useBranches().data?.find((b) => b.id === branchId)
  const { lang } = useLang()
  const t = useT()
  const branchName = branch && (
    <b style={{ color: 'var(--text)' }}>
      {branch.name} ({branch.code})
    </b>
  )
  return (
    <>
      <PageHeader
        title={
          <>
            <span className="bn">ভর্তি</span>
            {lang === 'en' && ' (Admission)'}
          </>
        }
        subtitle={
          branchName ? (
            lang === 'bn' ? (
              <>
                {branchName} {t('branch: admitting here.')}{' '}
                {t('Fees are frozen the moment you save.')}
              </>
            ) : (
              <>Admitting at {branchName}. Fees are frozen the moment you save.</>
            )
          ) : (
            'Fees are frozen the moment you save.'
          )
        }
      />
      <RequireBranch why="The student is admitted at that branch.">
        {(id) =>
          admission ? (
            <AdmissionResult
              admission={admission}
              branchCode={branch?.code}
              onAdmitAnother={() => setAdmission(null)}
            />
          ) : (
            <AdmissionForm branchId={id} onAdmitted={setAdmission} />
          )
        }
      </RequireBranch>
    </>
  )
}
