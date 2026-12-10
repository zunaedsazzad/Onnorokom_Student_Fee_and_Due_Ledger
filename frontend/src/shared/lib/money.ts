/** Whole-taka amounts in Bangladeshi (lakh/crore) grouping: ৳ 1,25,000 (FR-UI-05). */
const takaFormat = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 0 })

/** Negative amounts (net cash after reversals) put the minus sign in front: −৳ 17,900. */
export function formatTaka(amount: number): string {
  const text = `৳ ${takaFormat.format(Math.abs(amount))}`
  return amount < 0 ? `−${text}` : text
}
