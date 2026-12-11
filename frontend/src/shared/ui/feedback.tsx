import type { ReactNode } from 'react'
import { useT, useTNode } from '@/shared/i18n/lang'
import { Icon, type IconName } from './Icon'

export function Spinner({ label = 'Loading…' }: { label?: string }) {
  const t = useT()
  return (
    <p className="loading-line" role="status">
      <span className="spinner" aria-hidden="true" />
      {t(label)}
    </p>
  )
}

/** Centred empty state: icon, a bold line and an optional helper line or action. */
export function EmptyState({
  children,
  icon,
  detail,
  action,
}: {
  children: ReactNode
  icon?: IconName
  detail?: ReactNode
  action?: ReactNode
}) {
  const tn = useTNode()
  return (
    <div className="empty">
      {icon && (
        <span className="empty-icon">
          <Icon name={icon} size={24} />
        </span>
      )}
      <strong>{tn(children)}</strong>
      {detail && <span>{tn(detail)}</span>}
      {action}
    </div>
  )
}

/** H1 with a muted subtitle line and optional actions on the right. */
export function PageHeader({
  title,
  subtitle,
  actions,
}: {
  title: ReactNode
  subtitle?: ReactNode
  actions?: ReactNode
}) {
  const tn = useTNode()
  return (
    <header className="page-head">
      <div className="page-head-text">
        <h1>{tn(title)}</h1>
        {subtitle && <p className="muted page-subtitle">{tn(subtitle)}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </header>
  )
}

/** A panel heading with its square icon, as on every panel in the design. */
export function PanelTitle({
  id,
  icon,
  danger,
  hint,
  children,
}: {
  id?: string
  icon: IconName
  danger?: boolean
  hint?: ReactNode
  children: ReactNode
}) {
  const tn = useTNode()
  return (
    <div className="panel-title">
      <span className={danger ? 'title-icon title-icon-danger' : 'title-icon'}>
        <Icon name={icon} />
      </span>
      {hint ? (
        <div>
          <h2 id={id}>{tn(children)}</h2>
          <p className="hint" style={{ marginTop: 2 }}>
            {tn(hint)}
          </p>
        </div>
      ) : (
        <h2 id={id}>{tn(children)}</h2>
      )}
    </div>
  )
}

/** Skeleton rows for a table that is loading for the first time. */
export function TableSkeleton({
  label,
  columns,
  rows = 8,
}: {
  label: string
  columns: string
  rows?: number
}) {
  const count = columns.split(' ').length
  return (
    <section className="panel sk-stack" aria-busy="true">
      <Spinner label={label} />
      {Array.from({ length: rows }, (_, r) => (
        <div key={r} className="sk-row" style={{ gridTemplateColumns: columns }}>
          {Array.from({ length: count }, (_, c) => (
            <span key={c} className="sk" style={{ width: `${70 + ((r * 7 + c * 13) % 30)}%` }} />
          ))}
        </div>
      ))}
    </section>
  )
}

/** Skeleton for a report: four cards and a panel. */
export function ReportSkeleton({ label }: { label: string }) {
  return (
    <div className="sk-stack" aria-busy="true">
      <Spinner label={label} />
      <div className="cards">
        {[50, 60, 55, 45].map((w) => (
          <div key={w} className="card">
            <span className="sk" style={{ width: `${w}%` }} />
            <span className="sk" style={{ height: 26, width: `${w + 25}%`, marginTop: 8 }} />
          </div>
        ))}
      </div>
      <div className="panel sk-stack" style={{ gap: 20 }}>
        <span className="sk" style={{ width: 140, height: 16 }} />
        {[100, 92, 96, 88].map((w) => (
          <span key={w} className="sk" style={{ width: `${w}%` }} />
        ))}
      </div>
    </div>
  )
}
