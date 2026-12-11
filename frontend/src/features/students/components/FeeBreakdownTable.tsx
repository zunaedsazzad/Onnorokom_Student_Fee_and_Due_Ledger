import { Money } from '@/shared/ui/Money'
import { useT } from '@/shared/i18n/lang'

export interface BreakdownRow {
  key: string
  name: string
  fee: number
  discount: number
  payable: number
}

interface Props {
  caption: string
  rows: BreakdownRow[]
  totals: { totalFee: number; totalDiscount: number; totalPayable: number }
  /** Colour the total payable as money still owed (the admission preview). */
  emphasiseTotal?: boolean
  compact?: boolean
}

/** Course-wise fee, discount share and payable, with totals (FR-AD-05, BR-06). */
export function FeeBreakdownTable({
  caption,
  rows,
  totals,
  emphasiseTotal,
  compact = true,
}: Props) {
  const t = useT()
  return (
    <div className="table-scroll">
      <table className={compact ? 'tbl tbl-compact fee-breakdown' : 'tbl fee-breakdown'}>
        <caption>{t(caption)}</caption>
        <thead>
          <tr>
            <th scope="col" style={{ width: '34%' }}>
              {t('Course')}
            </th>
            <th scope="col" className="num" style={{ width: '22%' }}>
              {t('Fee')}
            </th>
            <th scope="col" className="num" style={{ width: '20%' }}>
              {t('Discount')}
            </th>
            <th scope="col" className="num" style={{ width: '24%' }}>
              {t('Payable')}
            </th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.key}>
              <th scope="row">{row.name}</th>
              <td className="num">
                <Money amount={row.fee} />
              </td>
              <td className="num">
                <Money amount={row.discount} tone="muted" />
              </td>
              <td className="num">
                <Money amount={row.payable} />
              </td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">{t('Total')}</th>
            <td className="num" data-testid="total-fee">
              <Money amount={totals.totalFee} />
            </td>
            <td className="num" data-testid="total-discount">
              <Money amount={totals.totalDiscount} />
            </td>
            <td
              className="num"
              data-testid="total-payable"
              style={emphasiseTotal ? { color: 'var(--due)' } : undefined}
            >
              <Money amount={totals.totalPayable} />
            </td>
          </tr>
        </tfoot>
      </table>
    </div>
  )
}
