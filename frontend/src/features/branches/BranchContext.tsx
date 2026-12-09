import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'
import { safeStorage } from '@/shared/lib/storage'

const STORAGE_KEY = 'feeledger.selectedBranchId'

interface BranchSelection {
  branchId: string | null
  setBranchId: (id: string | null) => void
}

const BranchContext = createContext<BranchSelection | null>(null)

/**
 * The branch picked in the top dropdown. Every payment and report uses it, and it survives page
 * reloads (FR-BR-04).
 */
export function BranchProvider({ children }: { children: ReactNode }) {
  const [branchId, setState] = useState<string | null>(() => safeStorage.get(STORAGE_KEY))

  const setBranchId = useCallback((id: string | null) => {
    safeStorage.set(STORAGE_KEY, id)
    setState(id)
  }, [])

  const value = useMemo(() => ({ branchId, setBranchId }), [branchId, setBranchId])
  return <BranchContext.Provider value={value}>{children}</BranchContext.Provider>
}

// Hook lives beside its provider on purpose; fast refresh falls back to a full reload here.
// oxlint-disable-next-line react/only-export-components
export function useSelectedBranch(): BranchSelection {
  const ctx = useContext(BranchContext)
  if (!ctx) throw new Error('useSelectedBranch must be used inside <BranchProvider>')
  return ctx
}
