import type { PaymentMethod } from '@/features/payments/types'

/** A payment taken on the report's day. No status on purpose: later reversals never edit a past day (FR-CL-05). */
export interface CollectionPayment {
  paymentId: string
  receiptNo: string
  studentId: string
  studentName: string
  registrationNo: string
  amount: number
  receivedAt: string
  /** EX-02/03; optional so older test fixtures and cached data still type-check. */
  method?: PaymentMethod
  transactionId?: string | null
  cashierName?: string | null
}

/** A reversal made on the report's day of a payment taken at this branch, on any day. */
export interface CollectionReversal {
  reversalId: string
  paymentId: string
  receiptNo: string
  studentId: string
  studentName: string
  registrationNo: string
  amount: number
  reason: string
  reversedAt: string
  paymentReceivedAt: string
  reversingBranchName: string
  /** The original payment's method: the reversal comes off that method's total. */
  method?: PaymentMethod
  cashierName?: string | null
}

export interface CollectionSummary {
  paymentCount: number
  grossCollected: number
  reversalCount: number
  totalReversed: number
  netCash: number
  /** EX-03: the day split by method, only methods with activity. */
  byMethod?: CollectionMethodTotal[]
}

export interface CollectionMethodTotal {
  method: PaymentMethod
  paymentCount: number
  collected: number
  reversed: number
  net: number
}

/** GET /branches/{id}/collections?date=YYYY-MM-DD (FR-CL-01..04). */
export interface CollectionReport {
  branchId: string
  branchName: string
  branchCode: string
  date: string
  summary: CollectionSummary
  payments: CollectionPayment[]
  reversals: CollectionReversal[]
}

/** One program's line on the branch due report (FR-DR-02). */
export interface DueReportRow {
  programId: string
  name: string
  students: number
  payable: number
  /** Net of reversals, from payments taken at any branch (FR-DR-03). */
  paid: number
  due: number
  studentsWithDue: number
}

export interface DueReportTotals {
  students: number
  payable: number
  paid: number
  due: number
  studentsWithDue: number
}

/** GET /branches/{id}/due-report[?asOf=YYYY-MM-DD] (FR-DR-01..04). */
export interface DueReport {
  branchId: string
  branchName: string
  branchCode: string
  /** Absent for the current state. */
  asOf?: string
  programs: DueReportRow[]
  totals: DueReportTotals
}
