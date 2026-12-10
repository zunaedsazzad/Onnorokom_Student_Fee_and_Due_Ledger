import { useQuery } from '@tanstack/react-query'
import { http } from '@/shared/api/httpClient'
import type { Branch, CreateBranchInput } from './types'

export const branchKeys = {
  all: ['branches'] as const,
}

export function useBranches() {
  return useQuery({
    queryKey: branchKeys.all,
    queryFn: ({ signal }) => http.get<Branch[]>('/branches', undefined, signal),
    staleTime: 5 * 60_000,
  })
}

export const createBranch = (input: CreateBranchInput) => http.post<Branch>('/branches', input)
