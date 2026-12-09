import type { ReactNode } from 'react'

interface FieldProps {
  /** id of the control inside; the label and error are linked to it. */
  id: string
  label: ReactNode
  error?: string
  hint?: ReactNode
  children: ReactNode
}

/**
 * Label + control + hint + error, with the error shown right next to the field (FR-AD-06).
 * Give the control `aria-invalid` and `aria-describedby={fieldDescribedBy(id, error)}`.
 */
export function Field({ id, label, error, hint, children }: FieldProps) {
  return (
    <div className={error ? 'field field-invalid' : 'field'}>
      <label htmlFor={id}>{label}</label>
      {children}
      {hint && !error && (
        <p id={`${id}-hint`} className="field-hint">
          {hint}
        </p>
      )}
      {error && (
        <p id={`${id}-error`} className="field-error" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
