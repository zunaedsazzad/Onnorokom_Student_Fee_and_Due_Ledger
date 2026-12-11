import { Fragment } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { BranchSelector } from '@/features/branches/BranchSelector'
import { CashierSelector } from '@/features/branches/CashierSelector'
import { ErrorBoundary } from '@/shared/ui/ErrorBoundary'
import { Icon, type IconName } from '@/shared/ui/Icon'
import { useLang, useT, type Lang } from '@/shared/i18n/lang'
import { useTheme } from '../theme'

const NAV: { group: string; items: { to: string; label: string; icon: IconName }[] }[] = [
  {
    group: 'Desk',
    items: [
      { to: '/students', label: 'Student তালিকা', icon: 'users' },
      { to: '/admission', label: 'ভর্তি', icon: 'userPlus' },
    ],
  },
  {
    group: 'Reports',
    items: [
      { to: '/collections', label: 'দৈনিক collection', icon: 'cash' },
      { to: '/due-report', label: 'Due report', icon: 'chart' },
    ],
  },
  {
    group: 'Admin',
    items: [
      { to: '/setup', label: 'Setup', icon: 'sliders' },
      { to: '/audit-log', label: 'Audit log', icon: 'clock' },
    ],
  },
]

/**
 * Top navbar (panel name, Dhaka-time note, theme toggle) over a left sidebar of page links. The
 * branch box sits top right, under the navbar. On phones the sidebar becomes a strip.
 */
export function AppLayout() {
  const { pathname } = useLocation()
  const { theme, toggle } = useTheme()
  const dark = theme === 'dark'
  const t = useT()
  return (
    <div className="shell">
      <header className="topbar">
        <Link
          className="brand"
          to="/students"
          aria-label={t('Udvash Office Panel, go to the student list')}
        >
          <span className="brand-mark" aria-hidden="true">
            ৳
          </span>
          <span className="brand-name">
            <strong>{t('Udvash Office Panel')}</strong>
            <span>{t('Fee & Due Ledger')}</span>
          </span>
        </Link>
        <div className="topbar-end">
          <p className="topbar-clock">
            <Icon name="clock" size={15} />
            {t('All times in Dhaka (UTC+6)')}
          </p>
          <LanguageSwitch />
          <button type="button" className="theme-toggle" aria-pressed={dark} onClick={toggle}>
            <Icon name={dark ? 'sun' : 'moon'} />
            <span className="tt-label">{t('Dark mode')}</span>
          </button>
        </div>
      </header>
      <div className="app">
        <div className="sb-slot">
          <aside className="sidebar" aria-label={t('Main menu')}>
            <nav className="sb-nav" aria-label={t('Pages')}>
              {NAV.map(({ group, items }) => (
                <Fragment key={group}>
                  <p className="nav-group">{t(group)}</p>
                  {items.map((item) => (
                    <NavLink key={item.to} to={item.to} className="nav-item">
                      <Icon name={item.icon} size={20} />
                      <span>{t(item.label)}</span>
                    </NavLink>
                  ))}
                </Fragment>
              ))}
            </nav>
          </aside>
        </div>
        <main className="main">
          <div className="branch-bar">
            <CashierSelector />
            <BranchSelector />
          </div>
          <div className="main-inner">
            <ErrorBoundary resetKey={pathname}>
              <Outlet />
            </ErrorBoundary>
          </div>
        </main>
      </div>
    </div>
  )
}

const LANGS: { value: Lang; label: string; name: string }[] = [
  { value: 'en', label: 'EN', name: 'English' },
  { value: 'bn', label: 'বাংলা', name: 'Bangla' },
]

/** English / বাংলা; the choice is remembered in this browser. */
function LanguageSwitch() {
  const { lang, setLang } = useLang()
  const t = useT()
  return (
    <div className="lang-switch" role="group" aria-label={t('Language')}>
      {LANGS.map((l) => (
        <button
          key={l.value}
          type="button"
          lang={l.value}
          className={l.value === 'bn' ? 'bn' : undefined}
          aria-pressed={lang === l.value}
          title={l.name}
          onClick={() => setLang(l.value)}
        >
          {l.label}
        </button>
      ))}
    </div>
  )
}
