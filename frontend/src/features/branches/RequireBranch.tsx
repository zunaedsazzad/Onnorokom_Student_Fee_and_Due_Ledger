import type { ReactNode } from 'react'
import { Icon } from '@/shared/ui/Icon'
import { useSelectedBranch } from './BranchContext'
import { useT } from '@/shared/i18n/lang'

const DEFAULT_WHY = 'It decides the receipt series and which reports you see.'

/**
 * Gates payment and report actions until a branch is chosen (FR-BR-05).
 * Render-prop form hands the branch id to children so they never handle `null`.
 */
export function RequireBranch({
  children,
  why = DEFAULT_WHY,
  compact = false,
}: {
  children: (branchId: string) => ReactNode
  /** Second sentence of the gate: what the branch is used for on this screen. */
  why?: string
  compact?: boolean
}) {
  const { branchId } = useSelectedBranch()
  if (!branchId) return <BranchGate why={why} compact={compact} />
  return <>{children(branchId)}</>
}

export function BranchGate({
  why = DEFAULT_WHY,
  compact = false,
}: {
  why?: string
  compact?: boolean
}) {
  const t = useT()
  return (
    <div className="gate" role="note" style={compact ? { padding: 20 } : undefined}>
      <span className="gate-arrow" style={compact ? { width: 46, height: 46 } : undefined}>
        <Icon name="arrowUp" size={compact ? 22 : 26} strokeWidth={2.4} />
      </span>
      <div>
        <strong>{t('Select your branch first.')}</strong>
        <p className="muted" style={{ marginTop: 4 }}>
          {t('Use the Branch box at the top right.')} {t(why)}
        </p>
      </div>
    </div>
  )
}
