import { http } from '@/shared/api/httpClient'
import type { Admission, AdmitStudentInput } from './types'

export const studentKeys = {
  all: ['students'] as const,
  detail: (id: string) => ['students', id] as const,
}

export const admitStudent = (input: AdmitStudentInput) => http.post<Admission>('/students', input)
