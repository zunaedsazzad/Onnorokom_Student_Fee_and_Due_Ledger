import { useState } from 'react'
import { RequireBranch } from '@/features/branches/RequireBranch'
import { AdmissionForm } from '@/features/students/components/AdmissionForm'
import { AdmissionResult } from '@/features/students/components/AdmissionResult'
import type { Admission } from '@/features/students/types'

export function AdmissionPage() {
  const [admission, setAdmission] = useState<Admission | null>(null)
  return (
    <section>
      <h1>ভর্তি (Admission)</h1>
      <RequireBranch>
        {(branchId) =>
          admission ? (
            <AdmissionResult admission={admission} onAdmitAnother={() => setAdmission(null)} />
          ) : (
            <AdmissionForm branchId={branchId} onAdmitted={setAdmission} />
          )
        }
      </RequireBranch>
    </section>
  )
}
