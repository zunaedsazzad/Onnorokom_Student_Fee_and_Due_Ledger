export interface Course {
  id: string
  programId: string
  name: string
  /** Current fee in whole taka. Admitted students keep the fee they were admitted with (FR-PG-06). */
  fee: number
  position: number
  updatedAt: string
}

export interface Program {
  id: string
  name: string
  createdAt: string
  /** In entry order. */
  courses: Course[]
}

export interface FeeChange {
  id: string
  oldFee: number
  newFee: number
  changedAt: string
}

export interface CreateProgramInput {
  name: string
  courses: { name: string; fee: number }[]
}
