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
}

/** POST /students/{id}/payments body. `receivedAt` null means "now" on the server (FR-PY-04). */
export interface RecordPaymentInput {
  amount: number
  receivedAt: string | null
  branchId: string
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
}
