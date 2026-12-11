import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { Paged } from '@/features/students/types'
import { http } from '@/shared/api/httpClient'

/** One row written to the database (EX-10). */
export interface AuditEntry {
  id: string
  at: string
  action: 'Created' | 'Updated'
  entityType: string
  entityId: string
  /** The cashier on the payment or reversal saved at the same time; null for office actions. */
  actor: string | null
  /** field → value for a new row; field → { old, new } for a change. */
  changes: Record<string, unknown>
}

export interface AuditQuery {
  entityType?: string
  entityId?: string
  page: number
}

/** The kinds of rows the log records, as the server names them. */
export const AUDIT_TYPES = [
  'Payment',
  'Reversal',
  'Student',
  'StudentCourse',
  'Course',
  'CourseFeeChange',
  'AcademicProgram',
  'Branch',
  'Cashier',
] as const

export function useAuditLog(query: AuditQuery) {
  return useQuery({
    queryKey: ['audit', query],
    queryFn: ({ signal }) =>
      http.get<Paged<AuditEntry>>('/audit-log', { ...query, size: 25 }, signal),
    placeholderData: keepPreviousData,
  })
}
