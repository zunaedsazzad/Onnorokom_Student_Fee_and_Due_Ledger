import { NavLink, Outlet, useLocation } from 'react-router'
import { BranchSelector } from '@/features/branches/BranchSelector'
import { ErrorBoundary } from '@/shared/ui/ErrorBoundary'

const NAV = [
  { to: '/setup', label: 'Setup' },
  { to: '/admission', label: 'ভর্তি' },
  { to: '/students', label: 'Student তালিকা' },
  { to: '/collections', label: 'দৈনিক collection' },
  { to: '/due-report', label: 'Due report' },
] as const

export function AppLayout() {
  const { pathname } = useLocation()
  return (
    <div className="app">
      <header className="app-header">
        <strong className="brand">Fee &amp; Due Ledger</strong>
        <nav>
          {NAV.map((item) => (
            <NavLink key={item.to} to={item.to}>
              {item.label}
            </NavLink>
          ))}
        </nav>
        <BranchSelector />
      </header>
      <main className="app-main">
        <ErrorBoundary resetKey={pathname}>
          <Outlet />
        </ErrorBoundary>
      </main>
    </div>
  )
}
