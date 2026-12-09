import { formatTaka } from './money'

describe('formatTaka', () => {
  it('uses Bangladeshi lakh grouping', () => {
    expect(formatTaka(125000)).toBe('৳ 1,25,000')
    expect(formatTaka(15300)).toBe('৳ 15,300')
    expect(formatTaka(0)).toBe('৳ 0')
  })
})
