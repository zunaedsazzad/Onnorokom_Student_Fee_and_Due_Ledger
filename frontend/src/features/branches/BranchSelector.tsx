import { useEffect } from 'react'
import { useBranches } from './api'
import { useSelectedBranch } from './BranchContext'

/** Branch dropdown shown at the top of every page (FR-BR-04). */
export function BranchSelector() {
  const { data: branches, isPending, isError, refetch } = useBranches()
  const { branchId, setBranchId } = useSelectedBranch()

  // Forget a remembered branch that no longer exists.
  useEffect(() => {
    if (branches && branchId && !branches.some((b) => b.id === branchId)) setBranchId(null)
  }, [branches, branchId, setBranchId])

  if (isError) {
    return (
      <span className="branch-selector branch-selector-error">
        Branches unavailable{' '}
        <button type="button" className="link-button" onClick={() => void refetch()}>
          Retry
        </button>
      </span>
    )
  }

  return (
    <label className="branch-selector">
      <span>Branch</span>
      <select
        value={branchId ?? ''}
        disabled={isPending}
        onChange={(e) => setBranchId(e.target.value || null)}
      >
        <option value="">{isPending ? 'Loading…' : '— Select your branch —'}</option>
        {branches?.map((b) => (
          <option key={b.id} value={b.id}>
            {b.code} · {b.name}
          </option>
        ))}
      </select>
    </label>
  )
}
