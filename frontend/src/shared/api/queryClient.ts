import { QueryClient } from '@tanstack/react-query'
import { ApiError } from './ApiError'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
      // Retry only transient failures; a 4xx answer will not change on retry.
      retry: (failureCount, error) =>
        failureCount < 2 &&
        (!(error instanceof ApiError) || error.status === 0 || error.status >= 500),
    },
    mutations: {
      // Money writes are never retried automatically; the idempotency key makes a manual retry safe.
      retry: false,
    },
  },
})
