/** A saved payment (FR-PY-07). Times are ISO strings in Dhaka offset. */
export interface Payment {
  id: string
  studentId: string
  branchId: string
  branchName: string
  /** Branch code + 7-digit branch serial, e.g. 0010000042 (FR-RC-01). */
  receiptNo: string
  amount: number
  receivedAt: string
  recordedAt: string
  dueAfter: number
  /** EX-03. Optional only because a replay cached before the upgrade lacks it; absent means Cash. */
  method?: PaymentMethod
  transactionId?: string | null
  /** EX-02: who took the money, when the branch has a cashier list. */
  cashierName?: string | null
}

/** How the money came in (EX-03). Every method but Cash needs the provider's transaction id. */
export const PAYMENT_METHODS = ['Cash', 'bKash', 'Nagad', 'Rocket', 'Card', 'Bank'] as const
export type PaymentMethod = (typeof PAYMENT_METHODS)[number]

/** POST /students/{id}/payments body. `receivedAt` null means "now" on the server (FR-PY-04). */
export interface RecordPaymentInput {
  amount: number
  receivedAt: string | null
  branchId: string
  method?: PaymentMethod
  transactionId?: string | null
  cashierId?: string | null
}

/** 201 for a new payment, 200 with the same body for a replay (FR-PY-08). */
export interface RecordPaymentResult {
  payment: Payment
  receiptNo: string
  /** The due right after this payment. */
  due: number
}

/** GET /payments/{id}: what the printed receipt shows (FR-RC-05). */
export interface Receipt {
  paymentId: string
  receiptNo: string
  amount: number
  receivedAt: string
  recordedAt: string
  dueAfter: number
  status: 'Active' | 'Reversed'
  studentId: string
  studentName: string
  registrationNo: string
  programName: string
  branchId: string
  branchName: string
  branchCode: string
  method?: PaymentMethod
  transactionId?: string | null
  cashierName?: string | null
}

/** POST /payments/{id}/reversal body (FR-RV-01). */
export interface ReversePaymentInput {
  reason: string
  /** The branch in the top dropdown, kept for audit; the report counts the original branch. */
  branchId: string
  cashierId?: string | null
}

export interface Reversal {
  id: string
  paymentId: string
  studentId: string
  receiptNo: string
  amount: number
  reason: string
  reversedAt: string
  paymentBranchId: string
  reversingBranchId: string
  reversingBranchName: string
  dueAfter: number
  cashierName?: string | null
}

/** 201 for a new reversal, 200 with the same body for a replay. */
export interface ReversePaymentResult {
  reversal: Reversal
  /** The due right after the reversal. */
  due: number
}
