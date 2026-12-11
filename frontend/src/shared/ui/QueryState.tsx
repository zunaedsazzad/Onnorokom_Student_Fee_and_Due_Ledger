import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { ErrorMessage } from './ErrorMessage'
import { Spinner } from './feedback'

/** Loading → spinner (or a skeleton), error → readable message with retry, success → children(data). */
export function QueryState<T>({
  query,
  children,
  loadingLabel,
  loading,
}: {
  query: UseQueryResult<T>
  children: (data: T) => ReactNode
  loadingLabel?: string
  /** A skeleton to show instead of the plain spinner line. */
  loading?: ReactNode
}) {
  if (query.isPending) return <>{loading ?? <Spinner label={loadingLabel} />}</>
  if (query.isError)
    return <ErrorMessage error={query.error} onRetry={() => void query.refetch()} />
  return <>{children(query.data)}</>
}
