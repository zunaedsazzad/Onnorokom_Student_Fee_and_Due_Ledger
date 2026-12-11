import { DateTime } from '@/shared/ui/DateTime'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { useFeeHistory } from '../api'
import { useT } from '@/shared/i18n/lang'

/** Old fee → new fee and when, newest first, as a small timeline (FR-PG-05). */
export function FeeHistory({ courseId, courseName }: { courseId: string; courseName: string }) {
  const query = useFeeHistory(courseId, true)
  const t = useT()
  return (
    <div className="history">
      <span className="eyebrow">
        {courseName} · {t('fee history')}
      </span>
      <QueryState query={query} loadingLabel="Loading fee history…">
        {(changes) =>
          changes.length === 0 ? (
            <p className="muted" style={{ fontSize: 14 }}>
              {t('The fee has not been changed since the course was created.')}
            </p>
          ) : (
            <ol className="timeline" aria-label={t('Fee history')}>
              {changes.map((c) => (
                <li key={c.id}>
                  <b>
                    <Money amount={c.oldFee} /> → <Money amount={c.newFee} />
                  </b>{' '}
                  <span className="muted">
                    {t('on')} <DateTime value={c.changedAt} />
                  </span>
                </li>
              ))}
              <li className="origin">
                <span className="muted">
                  {t('Created at')} <Money amount={changes[changes.length - 1]!.oldFee} />
                </span>
              </li>
            </ol>
          )
        }
      </QueryState>
    </div>
  )
}
