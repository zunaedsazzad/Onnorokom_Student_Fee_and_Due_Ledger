import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useCallback, useRef } from 'react'
import type { FieldValues, UseFormSetError } from 'react-hook-form'
import { toUserMessage } from '@/shared/api/ApiError'
import { applyServerErrors } from '@/shared/lib/forms'
import { useToast } from '@/shared/ui/toast'

export interface ApiMutationOptions<TData, TVariables, TForm extends FieldValues> {
  mutationFn: (variables: TVariables) => Promise<TData>
  /** Toast shown on success, e.g. "Receipt 0010000042 issued" (FR-UI-06). */
  successMessage?: string | ((data: TData, variables: TVariables) => string)
  /** Queries to refetch after success, so screens update without a reload (FR-SD-06). */
  invalidate?: QueryKey[]
  onSuccess?: (data: TData, variables: TVariables) => void
  /** When given, server field errors are shown next to these form fields. */
  form?: { setError: UseFormSetError<TForm>; fields: readonly string[] }
}

/**
 * useMutation plus the app's conventions: success/error toasts, field errors mapped onto the form,
 * query invalidation, and a synchronous in-flight lock so a fast double-click can never send the
 * request twice (FR-UI-02). Use `submit` instead of `mutate`.
 */
export function useApiMutation<TData, TVariables, TForm extends FieldValues = FieldValues>(
  options: ApiMutationOptions<TData, TVariables, TForm>,
) {
  const toast = useToast()
  const queryClient = useQueryClient()
  const inFlight = useRef(false)

  const mutation = useMutation({
    mutationFn: options.mutationFn,
    onSuccess: async (data, variables) => {
      await Promise.all(
        (options.invalidate ?? []).map((queryKey) => queryClient.invalidateQueries({ queryKey })),
      )
      const message =
        typeof options.successMessage === 'function'
          ? options.successMessage(data, variables)
          : options.successMessage
      if (message) toast.show(message, 'success')
      options.onSuccess?.(data, variables)
    },
    onError: (error) => {
      if (options.form) applyServerErrors(options.form.setError, error, options.form.fields)
      toast.show(toUserMessage(error), 'error')
    },
  })

  const { mutateAsync } = mutation
  const submit = useCallback(
    async (variables: TVariables): Promise<TData | undefined> => {
      if (inFlight.current) return undefined
      inFlight.current = true
      try {
        return await mutateAsync(variables)
      } catch {
        return undefined // already surfaced through onError
      } finally {
        inFlight.current = false
      }
    },
    [mutateAsync],
  )

  return { ...mutation, submit }
}
