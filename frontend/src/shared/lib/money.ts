/** Whole-taka amounts in Bangladeshi (lakh/crore) grouping: ৳ 1,25,000 (FR-UI-05). */
const takaFormat = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 0 })

export function formatTaka(amount: number): string {
  return `৳ ${takaFormat.format(amount)}`
}
