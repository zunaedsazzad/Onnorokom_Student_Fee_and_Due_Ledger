import { RequireBranch } from '@/features/branches/RequireBranch'
export function AdmissionPage() {
  return (
    <section>
      <h1>ভর্তি (Admission)</h1>
      <RequireBranch>{() => <p className="hint">Admission form goes here.</p>}</RequireBranch>
    </section>
  )
}
