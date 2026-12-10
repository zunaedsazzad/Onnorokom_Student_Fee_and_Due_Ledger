import { useQuery } from '@tanstack/react-query'
import { http } from '@/shared/api/httpClient'
import type {
  Receipt,
  RecordPaymentInput,
  RecordPaymentResult,
  ReversePaymentInput,
  ReversePaymentResult,
} from './types'

export const paymentKeys = {
  receipt: (paymentId: string) => ['payments', 'receipt', paymentId] as const,
}

export interface RecordPaymentVariables {
  studentId: string
  body: RecordPaymentInput
  /** One key per payload, reused for a retry of the same payload (FR-UI-02, FR-PY-08). */
  idempotencyKey: string
}

export const recordPayment = ({ studentId, body, idempotencyKey }: RecordPaymentVariables) =>
  http.post<RecordPaymentResult>(`/students/${studentId}/payments`, body, idempotencyKey)

export interface ReversePaymentVariables {
  paymentId: string
  body: ReversePaymentInput
  idempotencyKey: string
}

export const reversePayment = ({ paymentId, body, idempotencyKey }: ReversePaymentVariables) =>
  http.post<ReversePaymentResult>(`/payments/${paymentId}/reversal`, body, idempotencyKey)

export function useReceipt(paymentId: string) {
  return useQuery({
    queryKey: paymentKeys.receipt(paymentId),
    queryFn: ({ signal }) => http.get<Receipt>(`/payments/${paymentId}`, undefined, signal),
  })
}
