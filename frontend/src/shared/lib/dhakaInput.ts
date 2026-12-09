import { DHAKA_TZ } from './time'

/**
 * Conversions between `<input type="datetime-local">` values and ISO timestamps, always in Dhaka
 * time. The input value is treated as Dhaka wall-clock time with plain string maths, never
 * `new Date(local)`, so the cashier computer's own time zone can never leak in (FR-UI-03).
 */
const LOCAL_VALUE = /^(\d{4}-\d{2}-\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?$/

const partsFormat = new Intl.DateTimeFormat('en-CA', {
  timeZone: DHAKA_TZ,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

/** "2026-12-10T11:30" → "2026-12-10T11:30:00+06:00". Throws on anything else. */
export function dhakaLocalToIso(localValue: string): string {
  const match = LOCAL_VALUE.exec(localValue)
  if (!match) throw new Error(`Not a date-time value: "${localValue}"`)
  const [, date, hour, minute, second = '00'] = match
  return `${date}T${hour}:${minute}:${second}+06:00`
}

/** Any instant → "YYYY-MM-DDTHH:mm" as Dhaka wall-clock time (for datetime-local inputs). */
export function isoToDhakaLocal(value: string | Date): string {
  const parts = Object.fromEntries(
    partsFormat
      .formatToParts(typeof value === 'string' ? new Date(value) : value)
      .map((p) => [p.type, p.value]),
  )
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`
}

/** Current Dhaka wall-clock time, e.g. for an input's `max` attribute. */
export function dhakaNowLocal(now: Date = new Date()): string {
  return isoToDhakaLocal(now)
}
