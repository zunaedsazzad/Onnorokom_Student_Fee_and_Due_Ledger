/** One key per form submission; reuse it when retrying that same submission (FR-PY-08). */
export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}
