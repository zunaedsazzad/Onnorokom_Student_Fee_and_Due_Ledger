/** All dates and times render in Asia/Dhaka whatever the cashier's computer timezone (FR-UI-03). */
export const DHAKA_TZ = 'Asia/Dhaka'

const dateTimeFormat = new Intl.DateTimeFormat('en-GB', {
  timeZone: DHAKA_TZ,
  day: '2-digit',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: true,
})

const isoDateFormat = new Intl.DateTimeFormat('en-CA', {
  timeZone: DHAKA_TZ,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
})

/** e.g. "10 Dec 2026, 02:05 pm" in Dhaka time. */
export function formatDhakaDateTime(value: string | Date): string {
  return dateTimeFormat.format(typeof value === 'string' ? new Date(value) : value)
}

/** The Dhaka calendar date (YYYY-MM-DD) of an instant; defaults to now. */
export function dhakaDate(value: Date = new Date()): string {
  return isoDateFormat.format(value)
}

/** A calendar date (YYYY-MM-DD) moved by whole days; no time zone involved. */
export function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
