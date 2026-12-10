/**
 * Client mirror of the server's FeeCalculator (BR-04..BR-06), for the live admission preview
 * (FR-AD-07). Both are tested against contracts/fee-calculation.vectors.json, so the preview and
 * the saved admission always agree to the taka. All maths is on integers below 2^53.
 */

export interface FeeLine {
  fee: number
  discount: number
  payable: number
}

export interface FeeBreakdown {
  lines: FeeLine[]
  totalFee: number
  totalDiscount: number
  totalPayable: number
}

export const MAX_FEE = 10_000_000

const PERCENT = /^(\d{1,3})(?:\.(\d{1,2}))?$/

/**
 * Discount percent → basis points (15 → 1500, 33.33 → 3333) with string maths, so 33.33 never
 * becomes 3332.999…. Returns null unless it is 0–100 with at most 2 decimals (BR-02).
 */
export function toBasisPoints(percent: string | number): number | null {
  const match = PERCENT.exec(String(percent).trim())
  if (!match) return null
  const bps = Number(match[1]) * 100 + Number((match[2] ?? '').padEnd(2, '0'))
  return bps <= 10_000 ? bps : null
}

/**
 * BR-04: total discount = round half up (total fee × percent ÷ 100).
 * BR-05: payable = fee − discount.
 * BR-06: split by largest remainder; ties go to the larger fee, then the earlier course.
 */
export function calculateFees(
  fees: readonly number[],
  discountPercent: string | number,
): FeeBreakdown {
  const bps = toBasisPoints(discountPercent)
  if (bps === null) throw new RangeError(`Invalid discount percent: ${discountPercent}`)
  for (const fee of fees) {
    if (!Number.isInteger(fee) || fee < 0 || fee > MAX_FEE)
      throw new RangeError(`Invalid course fee: ${fee}`)
  }

  const totalFee = fees.reduce((sum, fee) => sum + fee, 0)
  // ≤ 5·10⁸ × 10⁴: exact. Integer form of round-half-up for non-negative values.
  const totalDiscount = Math.floor((totalFee * bps + 5_000) / 10_000)

  const parts = fees.map((fee, index) => {
    if (totalFee === 0) return { fee, index, share: 0, remainder: 0 }
    const numerator = totalDiscount * fee // ≤ 5·10¹⁵ < 2⁵³
    const remainder = numerator % totalFee
    return { fee, index, share: (numerator - remainder) / totalFee, remainder } // exact division
  })

  let leftover = totalDiscount - parts.reduce((sum, p) => sum + p.share, 0)
  const byPriority = [...parts].sort(
    (a, b) => b.remainder - a.remainder || b.fee - a.fee || a.index - b.index,
  )
  for (const part of byPriority) {
    if (leftover-- <= 0) break
    part.share += 1
  }

  return {
    lines: parts.map(({ fee, share }) => ({ fee, discount: share, payable: fee - share })),
    totalFee,
    totalDiscount,
    totalPayable: totalFee - totalDiscount,
  }
}
