export interface Branch {
  id: string
  name: string
  /** 3-digit code, also the receipt prefix (FR-BR-01). */
  code: string
  createdAt: string
}

export interface CreateBranchInput {
  name: string
  code: string
}

/** Someone who takes money at one branch (EX-02). */
export interface Cashier {
  id: string
  branchId: string
  name: string
  createdAt: string
}
