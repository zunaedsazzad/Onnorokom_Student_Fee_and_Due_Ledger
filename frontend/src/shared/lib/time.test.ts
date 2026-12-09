import { dhakaDate } from './time'

describe('dhakaDate', () => {
  it('counts 00:30 Dhaka (18:30 UTC the previous day) on the Dhaka date', () => {
    expect(dhakaDate(new Date('2026-12-09T18:30:00Z'))).toBe('2026-12-10')
  })

  it('keeps 23:59 Dhaka on the same day', () => {
    expect(dhakaDate(new Date('2026-12-10T17:59:00Z'))).toBe('2026-12-10')
  })
})
