import { Money } from '@/shared/ui/Money'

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
}

/** Course-wise fee, discount share and payable, with totals (FR-AD-05, BR-06). */
export function FeeBreakdownTable({ caption, rows, totals }: Props) {
  return (
    <table className="table fee-breakdown">
      <caption>{caption}</caption>
      <thead>
        <tr>
          <th scope="col">Course</th>
          <th scope="col" className="num">
            Fee
          </th>
          <th scope="col" className="num">
            Discount
          </th>
          <th scope="col" className="num">
            Payable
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
              <Money amount={row.discount} />
            </td>
            <td className="num">
              <Money amount={row.payable} />
            </td>
          </tr>
        ))}
      </tbody>
      <tfoot>
        <tr>
          <th scope="row">Total</th>
          <td className="num" data-testid="total-fee">
            <Money amount={totals.totalFee} />
          </td>
          <td className="num" data-testid="total-discount">
            <Money amount={totals.totalDiscount} />
          </td>
          <td className="num" data-testid="total-payable">
            <Money amount={totals.totalPayable} />
          </td>
        </tr>
      </tfoot>
    </table>
  )
}
