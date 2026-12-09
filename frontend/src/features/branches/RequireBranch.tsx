import type { ReactNode } from 'react'
import { useSelectedBranch } from './BranchContext'

/**
 * Gates payment and report actions until a branch is chosen (FR-BR-05).
 * Render-prop form hands the branch id to children so they never handle `null`.
 */
export function RequireBranch({ children }: { children: (branchId: string) => ReactNode }) {
  const { branchId } = useSelectedBranch()
  if (!branchId) {
    return (
      <p className="hint" role="note">
        Select your branch first.
      </p>
    )
  }
  return <>{children(branchId)}</>
}
