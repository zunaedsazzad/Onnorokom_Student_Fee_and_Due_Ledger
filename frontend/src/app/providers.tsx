import { QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { BranchProvider } from '@/features/branches/BranchContext'
import { queryClient } from '@/shared/api/queryClient'
import { ToastProvider } from '@/shared/ui/toast'

export function AppProviders({ children }: { children: ReactNode }) {
  return (
    <QueryClientProvider client={queryClient}>
      <BranchProvider>
        <ToastProvider>{children}</ToastProvider>
      </BranchProvider>
    </QueryClientProvider>
  )
}
