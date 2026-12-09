import type { FieldPath, FieldValues, UseFormSetError } from 'react-hook-form'
import { ApiError } from '@/shared/api/ApiError'

/**
 * Puts server field errors (problem+json `errors`) next to the matching form fields
 * (FR-AD-06). Errors for fields the form does not have go to `root.server`.
 * Returns true when at least one field error was applied.
 */
export function applyServerErrors<T extends FieldValues>(
  setError: UseFormSetError<T>,
  error: unknown,
  formFields: readonly string[],
): boolean {
  if (!(error instanceof ApiError)) return false
  const entries = Object.entries(error.fieldErrors)
  if (entries.length === 0) return false

  const unknown: string[] = []
  for (const [field, messages] of entries) {
    const message = messages.join(' ')
    if (formFields.includes(field.split(/[.[]/)[0] ?? field)) {
      setError(field as FieldPath<T>, { type: 'server', message })
    } else {
      unknown.push(message)
    }
  }
  if (unknown.length > 0) setError('root.server', { type: 'server', message: unknown.join(' ') })
  return true
}
