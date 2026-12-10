import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { env } from '@/config/env'
import { http } from '@/shared/api/httpClient'
import type { CollectionReport } from './types'

export const reportKeys = {
  all: ['reports'] as const,
  collections: (branchId: string, date: string) =>
    [...reportKeys.all, 'collections', branchId, date] as const,
}

const path = (branchId: string) => `/branches/${branchId}/collections`

export function useCollectionReport(branchId: string, date: string) {
  return useQuery({
    queryKey: reportKeys.collections(branchId, date),
    queryFn: ({ signal }) => http.get<CollectionReport>(path(branchId), { date }, signal),
    placeholderData: keepPreviousData,
  })
}

/** A plain link: the server sends Content-Disposition, so the browser downloads the file (FR-CL-07). */
export function collectionCsvUrl(branchId: string, date: string): string {
  const url = new URL(`${env.apiBaseUrl}${path(branchId)}`)
  url.searchParams.set('date', date)
  url.searchParams.set('format', 'csv')
  return url.toString()
}
