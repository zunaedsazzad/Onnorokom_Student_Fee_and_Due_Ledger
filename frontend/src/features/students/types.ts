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
