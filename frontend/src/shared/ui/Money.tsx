import { formatTaka } from '@/shared/lib/money'

/** Whole-taka amount in Bangladeshi grouping, e.g. ৳ 1,25,000 (FR-UI-05). */
export function Money({ amount }: { amount: number }) {
  return <span className={amount < 0 ? 'money money-negative' : 'money'}>{formatTaka(amount)}</span>
}
