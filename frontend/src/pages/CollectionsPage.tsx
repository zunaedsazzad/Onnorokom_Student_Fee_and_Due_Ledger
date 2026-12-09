import { RequireBranch } from '@/features/branches/RequireBranch'
export function CollectionsPage() {
  return (
    <section>
      <h1>দৈনিক collection</h1>
      <RequireBranch>
        {() => <p className="hint">Daily collection report goes here.</p>}
      </RequireBranch>
    </section>
  )
}
