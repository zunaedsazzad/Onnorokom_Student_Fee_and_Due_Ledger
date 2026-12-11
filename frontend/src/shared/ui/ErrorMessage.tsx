import { toUserMessage } from '@/shared/api/ApiError'
import { useT } from '@/shared/i18n/lang'
import { Icon } from './Icon'

/** Inline, plain-language error for a failed query or mutation. */
export function ErrorMessage({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const t = useT()
  return (
    <div className="panel">
      <div className="empty" style={{ padding: '28px 12px' }}>
        <span
          className="empty-icon"
          style={{ background: 'var(--danger-soft)', color: 'var(--danger)' }}
        >
          <Icon name="alertCircle" size={24} />
        </span>
        <p className="query-error" role="alert" style={{ justifyContent: 'center' }}>
          {t(toUserMessage(error))}
        </p>
        {onRetry && (
          <button type="button" className="btn btn-secondary" onClick={onRetry}>
            {t('Retry')}
          </button>
        )}
      </div>
    </div>
  )
}
