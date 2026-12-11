import { useSyncExternalStore } from 'react'
import { safeStorage } from '@/shared/lib/storage'
import { useCashiers } from './api'

/**
 * Who is at this desk (EX-02): picked once per shift in the branch box, remembered per branch in
 * this browser, and sent with every payment and reversal. Shared between the branch box and the
 * forms through a tiny external store, like the language switch.
 */
const keyFor = (branchId: string) => `feeledger.cashier.${branchId}`
const listeners = new Set<() => void>()

export function setDeskCashier(branchId: string, cashierId: string | null) {
  safeStorage.set(keyFor(branchId), cashierId)
  listeners.forEach((l) => l())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export interface DeskCashier {
  /** The chosen cashier's id, only if they are still on the branch's list. */
  cashierId: string | null
  cashierName: string | null
  /** True when the branch has a cashier list but nobody is picked: money writes must wait. */
  missing: boolean
  isPending: boolean
}

export function useDeskCashier(branchId: string | null): DeskCashier {
  const stored = useSyncExternalStore(subscribe, () =>
    branchId ? safeStorage.get(keyFor(branchId)) : null,
  )
  const { data: cashiers, isPending } = useCashiers(branchId)
  const cashier = cashiers?.find((c) => c.id === stored) ?? null
  return {
    cashierId: cashier?.id ?? null,
    cashierName: cashier?.name ?? null,
    missing: Boolean(cashiers && cashiers.length > 0 && !cashier),
    isPending: Boolean(branchId) && isPending,
  }
}
