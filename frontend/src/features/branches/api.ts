import { useQuery } from '@tanstack/react-query'
import { http } from '@/shared/api/httpClient'
import type { Branch, Cashier, CreateBranchInput } from './types'

export const branchKeys = {
  all: ['branches'] as const,
  cashiers: (branchId: string) => ['branches', branchId, 'cashiers'] as const,
}

export function useBranches() {
  return useQuery({
    queryKey: branchKeys.all,
    queryFn: ({ signal }) => http.get<Branch[]>('/branches', undefined, signal),
    staleTime: 5 * 60_000,
  })
}

export const createBranch = (input: CreateBranchInput) => http.post<Branch>('/branches', input)

/** The branch's cashier list (EX-02); empty when the branch has not set one up. */
export function useCashiers(branchId: string | null) {
  return useQuery({
    queryKey: branchKeys.cashiers(branchId ?? ''),
    queryFn: ({ signal }) =>
      http.get<Cashier[]>(`/branches/${branchId}/cashiers`, undefined, signal),
    enabled: Boolean(branchId),
    staleTime: 5 * 60_000,
  })
}

export const createCashier = ({ branchId, name }: { branchId: string; name: string }) =>
  http.post<Cashier>(`/branches/${branchId}/cashiers`, { name })
