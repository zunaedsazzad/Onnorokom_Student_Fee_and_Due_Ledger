import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { ErrorMessage } from './ErrorMessage'
import { Spinner } from './feedback'

/** Loading → spinner, error → readable message with retry, success → children(data). */
export function QueryState<T>({
  query,
  children,
  loadingLabel,
}: {
  query: UseQueryResult<T>
  children: (data: T) => ReactNode
  loadingLabel?: string
}) {
  if (query.isPending) return <Spinner label={loadingLabel} />
  if (query.isError)
    return <ErrorMessage error={query.error} onRetry={() => void query.refetch()} />
  return <>{children(query.data)}</>
}
