import vectorFile from '../../../../contracts/fee-calculation.vectors.json'
import { calculateFees, toBasisPoints } from './fees'

interface Vector {
  name: string
  fees: number[]
  discountPercent: string
  expected: {
    totalFee: number
    totalDiscount: number
    totalPayable: number
    lines: { fee: number; discount: number; payable: number }[]
  }
}

const vectors = (vectorFile as { vectors: Vector[] }).vectors

describe('calculateFees matches the shared vectors (same as the server, FR-AD-07)', () => {
  it('has the vectors', () => expect(vectors.length).toBeGreaterThanOrEqual(10))

  it.each(vectors.map((v) => [v.name, v] as const))('%s', (_name, vector) => {
    expect(calculateFees(vector.fees, vector.discountPercent)).toEqual(vector.expected)
  })
})

describe('calculateFees invariants', () => {
  it('parts add up, shares never exceed fees, payable never negative', () => {
    // Small deterministic PRNG (mulberry32) so failures are reproducible.
    let seed = 20261210
    const rand = () => {
      seed = (seed + 0x6d2b79f5) | 0
      let t = Math.imul(seed ^ (seed >>> 15), 1 | seed)
      t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296
    }
    const int = (max: number) => Math.floor(rand() * (max + 1))

    for (let run = 0; run < 3000; run++) {
      const fees = Array.from({ length: 1 + int(49) }, () =>
        int(3) === 0 ? int(9) : int(10_000_000),
      )
      const bps = int(10_000)
      const percent = `${Math.floor(bps / 100)}.${String(bps % 100).padStart(2, '0')}`

      const r = calculateFees(fees, percent)

      const context = `fees=${fees.join(',')} percent=${percent}`
      expect(
        r.lines.reduce((s, l) => s + l.discount, 0),
        context,
      ).toBe(r.totalDiscount)
      expect(
        r.lines.reduce((s, l) => s + l.payable, 0),
        context,
      ).toBe(r.totalPayable)
      expect(r.totalFee - r.totalDiscount, context).toBe(r.totalPayable)
      for (const l of r.lines) {
        expect(l.discount >= 0 && l.discount <= l.fee && l.payable >= 0, context).toBe(true)
      }
    }
  })

  it('rejects invalid input', () => {
    expect(() => calculateFees([1000], '12.345')).toThrow(RangeError)
    expect(() => calculateFees([1000], 101)).toThrow(RangeError)
    expect(() => calculateFees([1500.5], 10)).toThrow(RangeError)
    expect(() => calculateFees([-1], 10)).toThrow(RangeError)
    expect(() => calculateFees([10_000_001], 10)).toThrow(RangeError)
  })
})

describe('toBasisPoints', () => {
  it.each([
    ['15', 1500],
    [15, 1500],
    ['12.5', 1250],
    [33.33, 3333],
    ['0', 0],
    ['100', 10_000],
    ['100.00', 10_000],
    [' 7.05 ', 705],
  ] as const)('%s → %i', (input, bps) => expect(toBasisPoints(input)).toBe(bps))

  it.each(['12.345', '101', '100.01', '-1', '', 'abc', '1e2', '.5'])('rejects %j', (input) =>
    expect(toBasisPoints(input)).toBeNull(),
  )
})
