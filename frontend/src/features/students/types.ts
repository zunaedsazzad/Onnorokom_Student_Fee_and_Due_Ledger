import type { PaymentMethod } from '@/features/payments/types'
export interface StudentCourse {
  courseId: string
  /** Course name as it was at admission. */
  name: string
  /** Fee, discount share and payable copied at admission; later fee changes never touch them. */
  fee: number
  discount: number
  payable: number
}

export interface Student {
  id: string
  /** `{branchCode}{yy}{serial}`, e.g. 0012600001 (FR-AD-09). */
  registrationNo: string
  name: string
  mobile: string
  programId: string
  programName: string
  admissionBranchId: string
  admissionBranchName: string
  discountPercent: number
  totalFee: number
  totalDiscount: number
  totalPayable: number
  paidAmount: number
  due: number
  admittedAt: string
  courses: StudentCourse[]
}

export interface Warning {
  code: string
  message: string
}

export interface Admission {
  student: Student
  warnings: Warning[]
}

export interface AdmitStudentInput {
  name: string
  mobile: string
  programId: string
  courseIds: string[]
  discountPercent: number
  branchId: string
}

/** One row of the student list (FR-SL-01). */
export interface StudentListItem {
  id: string
  registrationNo: string
  name: string
  mobile: string
  programId: string
  programName: string
  admissionBranchId: string
  admissionBranchName: string
  totalPayable: number
  paidAmount: number
  due: number
  admittedAt: string
}

export interface Paged<T> {
  items: T[]
  page: number
  size: number
  totalItems: number
  totalPages: number
}

export type StudentSort = 'name' | '-name' | 'due' | '-due' | 'admittedAt' | '-admittedAt'

export interface StudentListQuery {
  q?: string
  branchId?: string
  programId?: string
  hasDue?: boolean
  page?: number
  sort?: StudentSort
}

export interface LedgerPayment {
  id: string
  receiptNo: string
  amount: number
  receivedAt: string
  recordedAt: string
  branchId: string
  branchName: string
  status: 'Active' | 'Reversed'
  dueAfter: number
  method?: PaymentMethod
  transactionId?: string | null
  cashierName?: string | null
}

export interface LedgerReversal {
  id: string
  paymentId: string
  /** The receipt number of the payment that was reversed. */
  receiptNo: string
  amount: number
  reason: string
  reversedAt: string
  reversingBranchId: string
  reversingBranchName: string
  dueAfter: number
  cashierName?: string | null
}

/** GET /students/{id}: snapshot, balance, payments and reversals (FR-SD-01..03). */
export interface StudentLedger {
  student: Student
  payments: LedgerPayment[]
  reversals: LedgerReversal[]
}
