import { useQuery } from '@tanstack/react-query'
import { http } from '@/shared/api/httpClient'
import type { Course, CreateProgramInput, FeeChange, Program } from './types'

export const programKeys = {
  all: ['programs'] as const,
  feeHistory: (courseId: string) => ['courses', courseId, 'fee-history'] as const,
}

export function usePrograms() {
  return useQuery({
    queryKey: programKeys.all,
    queryFn: ({ signal }) => http.get<Program[]>('/programs', undefined, signal),
    staleTime: 60_000,
  })
}

export function useFeeHistory(courseId: string, enabled: boolean) {
  return useQuery({
    queryKey: programKeys.feeHistory(courseId),
    queryFn: ({ signal }) =>
      http.get<FeeChange[]>(`/courses/${courseId}/fee-history`, undefined, signal),
    enabled,
  })
}

export const createProgram = (input: CreateProgramInput) => http.post<Program>('/programs', input)

export const changeCourseFee = ({ courseId, fee }: { courseId: string; fee: number }) =>
  http.patch<Course>(`/courses/${courseId}`, { fee })
