import { Icon } from '@/shared/ui/Icon'
import { useT } from '@/shared/i18n/lang'
import { useCashiers } from './api'
import { useSelectedBranch } from './BranchContext'
import { setDeskCashier, useDeskCashier } from './deskCashier'

/**
 * "Who is at this desk" beside the branch box (EX-02). Shown only when the branch has a cashier
 * list; then every payment and reversal names the cashier picked here.
 */
export function CashierSelector() {
  const { branchId } = useSelectedBranch()
  const { data: cashiers } = useCashiers(branchId)
  const desk = useDeskCashier(branchId)
  const t = useT()
  if (!branchId || !cashiers || cashiers.length === 0) return null

  return (
    <div className={desk.missing ? 'branch-box is-none' : 'branch-box'}>
      <label className="branch-label" htmlFor="desk-cashier">
        <Icon name={desk.missing ? 'warning' : 'users'} size={13} strokeWidth={2.4} />
        {t('Cashier')}
      </label>
      <span className="select-wrap">
        <select
          id="desk-cashier"
          className="branch-select"
          value={desk.cashierId ?? ''}
          onChange={(e) => setDeskCashier(branchId, e.target.value || null)}
        >
          <option value="">{t('— Who is at the desk? —')}</option>
          {cashiers.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </select>
        <Icon name="chevronDown" size={16} strokeWidth={2.2} />
      </span>
    </div>
  )
}
