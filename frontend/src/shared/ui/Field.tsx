import type { CSSProperties, ReactNode } from 'react'
import { useTNode } from '@/shared/i18n/lang'
import { Icon } from './Icon'

interface FieldProps {
  /** id of the control inside; the label and error are linked to it. */
  id: string
  label: ReactNode
  error?: string
  hint?: ReactNode
  /** Hide the label visually but keep it for screen readers (course rows in Setup). */
  hiddenLabel?: boolean
  className?: string
  style?: CSSProperties
  children: ReactNode
}

/**
 * Label + control + hint + error, with the error shown right next to the field (FR-AD-06).
 * Give the control `aria-invalid` and `aria-describedby={fieldDescribedBy(id, error)}`.
 */
export function Field({
  id,
  label,
  error,
  hint,
  hiddenLabel,
  className,
  style,
  children,
}: FieldProps) {
  const tn = useTNode()
  return (
    <div className={['field', className].filter(Boolean).join(' ')} style={style}>
      <label htmlFor={id} className={hiddenLabel ? 'sr-only' : 'label'}>
        {tn(label)}
      </label>
      {children}
      {hint && !error && (
        <p id={`${id}-hint`} className="hint">
          {tn(hint)}
        </p>
      )}
      {error && <FieldError id={`${id}-error`}>{error}</FieldError>}
    </div>
  )
}

/** The red error line with its icon, also used for list-level and server errors. */
export function FieldError({ id, children }: { id?: string; children: ReactNode }) {
  const tn = useTNode()
  return (
    <p id={id} className="error" role="alert">
      <Icon name="alertCircle" size={16} />
      <span>{tn(children)}</span>
    </p>
  )
}
