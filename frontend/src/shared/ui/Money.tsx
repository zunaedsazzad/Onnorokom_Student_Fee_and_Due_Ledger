import { formatTaka } from '@/shared/lib/money'

type Tone = 'due' | 'paid' | 'muted'

/** Whole-taka amount in Bangladeshi grouping, e.g. ৳ 1,25,000 (FR-UI-05). */
export function Money({ amount, tone }: { amount: number; tone?: Tone }) {
  const toneClass =
    amount < 0 ? 'money-neg' : tone === 'muted' ? 'muted' : tone ? `money-${tone}` : ''
  return (
    <span className={['money', toneClass].filter(Boolean).join(' ')}>{formatTaka(amount)}</span>
  )
}
