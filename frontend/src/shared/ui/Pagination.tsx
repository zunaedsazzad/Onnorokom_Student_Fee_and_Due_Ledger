import { useT } from '@/shared/i18n/lang'
import { Button } from './Button'

interface PaginationProps {
  page: number
  totalPages: number
  onPageChange: (page: number) => void
}

export function Pagination({ page, totalPages, onPageChange }: PaginationProps) {
  const t = useT()
  if (totalPages <= 1) return null
  return (
    <nav className="pager" aria-label={t('Pagination')}>
      <Button
        variant="secondary"
        size="small"
        disabled={page <= 1}
        onClick={() => onPageChange(page - 1)}
      >
        {t('← Previous')}
      </Button>
      <span className="pager-status">
        {t('Page {page} of {total}', { page, total: totalPages })}
      </span>
      <Button
        variant="secondary"
        size="small"
        disabled={page >= totalPages}
        onClick={() => onPageChange(page + 1)}
      >
        {t('Next →')}
      </Button>
    </nav>
  )
}
