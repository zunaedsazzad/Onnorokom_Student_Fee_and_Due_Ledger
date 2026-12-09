import { formatDhakaDateTime } from '@/shared/lib/time'

/** A timestamp shown in Dhaka time whatever the browser's time zone (FR-UI-03). */
export function DateTime({ value }: { value: string }) {
  return <time dateTime={value}>{formatDhakaDateTime(value)}</time>
}
