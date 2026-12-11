import { useEffect } from 'react'
import { Icon } from '@/shared/ui/Icon'
import { useBranches } from './api'
import { useSelectedBranch } from './BranchContext'
import { useT } from '@/shared/i18n/lang'

/** The "which branch is this desk" box at the top right, under the navbar (FR-BR-04). */
export function BranchSelector() {
  const { data: branches, isPending, isError, refetch } = useBranches()
  const { branchId, setBranchId } = useSelectedBranch()
  const t = useT()

  // Forget a remembered branch that no longer exists.
  useEffect(() => {
    if (branches && branchId && !branches.some((b) => b.id === branchId)) setBranchId(null)
  }, [branches, branchId, setBranchId])

  if (isError) {
    return (
      <div className="branch-box">
        <span className="branch-label">{t('Branch')}</span>
        <p className="branch-err">
          <Icon name="alertCircle" size={16} strokeWidth={2.2} />
          {t('Branches unavailable')}
        </p>
        <div>
          <button type="button" className="sb-link-btn" onClick={() => void refetch()}>
            {t('Retry')}
          </button>
        </div>
      </div>
    )
  }

  const none = !isPending && !branchId
  return (
    <div className={none ? 'branch-box is-none' : 'branch-box'}>
      <label className="branch-label" htmlFor="desk-branch">
        {!isPending && <Icon name={none ? 'warning' : 'pin'} size={13} strokeWidth={2.4} />}
        {t('Branch')}
      </label>
      <span className="select-wrap">
        <select
          id="desk-branch"
          className="branch-select"
          value={branchId ?? ''}
          disabled={isPending}
          onChange={(e) => setBranchId(e.target.value || null)}
        >
          <option value="">{t(isPending ? 'Loading…' : '— Select your branch —')}</option>
          {branches?.map((b) => (
            <option key={b.id} value={b.id}>
              {b.code} · {b.name}
            </option>
          ))}
        </select>
        {isPending ? (
          <span
            className="spinner"
            style={{ position: 'absolute', right: 12, top: 15, color: 'var(--muted)' }}
          />
        ) : (
          <Icon name="chevronDown" size={16} strokeWidth={2.2} />
        )}
      </span>
      {!isPending && (
        <span className="branch-note">
          {t(
            none ? 'Pick the branch this desk works at.' : 'Receipts and reports use this branch.',
          )}
        </span>
      )}
    </div>
  )
}
