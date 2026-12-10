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
