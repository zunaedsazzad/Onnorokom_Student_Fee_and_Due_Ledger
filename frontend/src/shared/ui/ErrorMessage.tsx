import { toUserMessage } from '@/shared/api/ApiError'

/** Inline, plain-language error for a failed query or mutation. */
export function ErrorMessage({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  return (
    <div role="alert" className="error-message">
      <span>{toUserMessage(error)}</span>
      {onRetry && (
        <button type="button" className="link-button" onClick={onRetry}>
          Retry
        </button>
      )}
    </div>
  )
}
