import { RouterProvider } from 'react-router'
import { ErrorBoundary } from '@/shared/ui/ErrorBoundary'
import { AppProviders } from './providers'
import { router } from './router'

export function App() {
  return (
    <ErrorBoundary>
      <AppProviders>
        <RouterProvider router={router} />
      </AppProviders>
    </ErrorBoundary>
  )
}
