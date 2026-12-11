import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { env } from '@/config/env'
import { http } from '@/shared/api/httpClient'
import type { CollectionReport, DueReport } from './types'

export const reportKeys = {
  all: ['reports'] as const,
  collections: (branchId: string, date: string) =>
    [...reportKeys.all, 'collections', branchId, date] as const,
  due: (branchId: string, asOf: string | undefined) =>
    [...reportKeys.all, 'due', branchId, asOf ?? 'now'] as const,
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

/** Without `asOf`: the current state. With it: as at the end of that Dhaka day (FR-DR-04). */
export function useDueReport(branchId: string, asOf: string | undefined) {
  return useQuery({
    queryKey: reportKeys.due(branchId, asOf),
    queryFn: ({ signal }) =>
      http.get<DueReport>(`/branches/${branchId}/due-report`, { asOf }, signal),
    placeholderData: keepPreviousData,
  })
}

/** The due report as a CSV download (EX-12). */
export function dueReportCsvUrl(branchId: string, asOf: string | undefined): string {
  const url = new URL(`${env.apiBaseUrl}/branches/${branchId}/due-report`)
  if (asOf) url.searchParams.set('asOf', asOf)
  url.searchParams.set('format', 'csv')
  return url.toString()
}
