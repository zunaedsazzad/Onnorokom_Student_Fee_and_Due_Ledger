import { DateTime } from '@/shared/ui/DateTime'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { useFeeHistory } from '../api'

/** Old fee → new fee and when, newest first (FR-PG-05). */
export function FeeHistory({ courseId }: { courseId: string }) {
  const query = useFeeHistory(courseId, true)
  return (
    <QueryState query={query} loadingLabel="Loading fee history…">
      {(changes) =>
        changes.length === 0 ? (
          <p className="hint">The fee has not been changed since the course was created.</p>
        ) : (
          <ol className="fee-history" aria-label="Fee history">
            {changes.map((c) => (
              <li key={c.id}>
                <Money amount={c.oldFee} /> → <Money amount={c.newFee} /> on{' '}
                <DateTime value={c.changedAt} />
              </li>
            ))}
          </ol>
        )
      }
    </QueryState>
  )
}
