import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { http } from '@/shared/api/httpClient'
import { env } from '@/config/env'
import type {
  Admission,
  AdmitStudentInput,
  Paged,
  StudentLedger,
  StudentListItem,
  StudentListQuery,
} from './types'

export const studentKeys = {
  all: ['students'] as const,
  list: (query: StudentListQuery) => ['students', 'list', query] as const,
  detail: (id: string) => ['students', 'detail', id] as const,
}

export const admitStudent = (input: AdmitStudentInput) => http.post<Admission>('/students', input)

export function useStudentList(query: StudentListQuery) {
  return useQuery({
    queryKey: studentKeys.list(query),
    queryFn: ({ signal }) =>
      http.get<Paged<StudentListItem>>('/students', { ...query, size: 20 }, signal),
    // Keep the current page on screen while the next one loads, so the table does not flash.
    placeholderData: keepPreviousData,
  })
}

export function useStudentLedger(id: string) {
  return useQuery({
    queryKey: studentKeys.detail(id),
    queryFn: ({ signal }) => http.get<StudentLedger>(`/students/${id}`, undefined, signal),
  })
}

/** The whole filtered list (not one page) as a CSV download (EX-12). */
export function studentListCsvUrl(query: StudentListQuery): string {
  const url = new URL(`${env.apiBaseUrl}/students`)
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== '' && key !== 'page')
      url.searchParams.set(key, String(value))
  }
  url.searchParams.set('format', 'csv')
  return url.toString()
}
