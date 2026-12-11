import { Link } from 'react-router'
import { useT } from '@/shared/i18n/lang'

export function NotFoundPage() {
  const t = useT()
  return (
    <section className="panel" style={{ display: 'flex', gap: 20, alignItems: 'center' }}>
      <span
        className="brand-mark"
        aria-hidden="true"
        style={{ width: 64, height: 64, fontSize: 22, fontFamily: 'var(--mono)' }}
      >
        404
      </span>
      <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
        <h1 style={{ fontSize: 22 }}>{t('Page not found')}</h1>
        <p className="muted">{t('This address isn’t in the ledger.')}</p>
        <Link to="/students" style={{ fontWeight: 600 }}>
          {t('Go to the student list')}
        </Link>
      </div>
    </section>
  )
}
