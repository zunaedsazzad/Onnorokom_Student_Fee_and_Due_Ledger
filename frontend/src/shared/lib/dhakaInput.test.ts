import { dhakaLocalToIso, dhakaNowLocal, isoToDhakaLocal } from './dhakaInput'

describe('dhakaInput', () => {
  it('reads a datetime-local value as Dhaka time', () => {
    expect(dhakaLocalToIso('2026-12-10T11:30')).toBe('2026-12-10T11:30:00+06:00')
    expect(dhakaLocalToIso('2026-12-10T00:05:09')).toBe('2026-12-10T00:05:09+06:00')
  })

  it('rejects anything that is not a datetime-local value', () => {
    expect(() => dhakaLocalToIso('10/12/2026 11:30')).toThrow()
    expect(() => dhakaLocalToIso('')).toThrow()
  })

  it('shows any instant as Dhaka wall-clock time', () => {
    expect(isoToDhakaLocal('2026-12-09T18:30:00Z')).toBe('2026-12-10T00:30')
    expect(isoToDhakaLocal('2026-12-10T11:30:00+06:00')).toBe('2026-12-10T11:30')
  })

  it('round-trips through the server format', () => {
    const local = '2026-12-10T23:59'
    expect(isoToDhakaLocal(dhakaLocalToIso(local))).toBe(local)
  })

  it('gives "now" in Dhaka', () => {
    expect(dhakaNowLocal(new Date('2026-12-10T17:59:00Z'))).toBe('2026-12-10T23:59')
  })
})
