import { useCallback, useRef } from 'react'
import { newIdempotencyKey, stableStringify } from '@/shared/lib/idempotency'

/**
 * One Idempotency-Key per submission (FR-UI-02, FR-PY-08):
 * - resubmitting the **same payload** (e.g. retry after a network error) reuses the key, so the
 *   server returns the original result instead of charging twice;
 * - a **changed payload** gets a new key (otherwise the server answers IDEMPOTENCY_KEY_REUSED);
 * - call `reset()` after success so the next submission is a new operation.
 */
export function useIdempotencyKey() {
  const current = useRef<{ fingerprint: string; key: string } | null>(null)

  const keyFor = useCallback((payload: unknown): string => {
    const fingerprint = stableStringify(payload)
    if (current.current?.fingerprint !== fingerprint) {
      current.current = { fingerprint, key: newIdempotencyKey() }
    }
    return current.current.key
  }, [])

  const reset = useCallback(() => {
    current.current = null
  }, [])

  return { keyFor, reset }
}
