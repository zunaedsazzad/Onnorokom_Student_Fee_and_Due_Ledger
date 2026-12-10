import { useCallback, useMemo } from 'react'
import { useSearchParams } from 'react-router'
import type { StudentListQuery, StudentSort } from './types'

export const SORTS: readonly StudentSort[] = [
  'name',
  '-name',
  'due',
  '-due',
  'admittedAt',
  '-admittedAt',
]
export const DEFAULT_SORT: StudentSort = 'name'

const isSort = (value: string | null): value is StudentSort => SORTS.includes(value as StudentSort)

/**
 * The list's search, filters, sort and page live in the URL (`?q=&programId=&hasDue=true&page=2`),
 * so a filtered list can be bookmarked, shared or linked to from the due report (FR-DR-05), and the
 * back button restores it. Unknown values are ignored rather than sent to the server.
 */
export function useStudentListParams() {
  const [params, setParams] = useSearchParams()

  const query = useMemo<StudentListQuery>(() => {
    const page = Number(params.get('page'))
    const sort = params.get('sort')
    return {
      q: params.get('q')?.trim() || undefined,
      branchId: params.get('branchId') || undefined,
      programId: params.get('programId') || undefined,
      hasDue: params.get('hasDue') === 'true' ? true : undefined,
      page: Number.isInteger(page) && page > 1 ? page : undefined,
      sort: isSort(sort) && sort !== DEFAULT_SORT ? sort : undefined,
    }
  }, [params])

  /** Merges a change into the URL. Anything but a page change goes back to page 1. */
  const update = useCallback(
    (patch: Partial<StudentListQuery>) => {
      setParams(
        (current) => {
          const next = new URLSearchParams(current)
          for (const [key, value] of Object.entries(patch)) {
            if (value === undefined || value === '' || value === false) next.delete(key)
            else next.set(key, String(value))
          }
          if (!('page' in patch) || patch.page === 1) next.delete('page')
          if (next.get('sort') === DEFAULT_SORT) next.delete('sort')
          return next
        },
        // Typing in the search box should not add a history entry per keystroke.
        { replace: 'q' in patch },
      )
    },
    [setParams],
  )

  return { query, update }
}
