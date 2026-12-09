/** A fresh Idempotency-Key (FR-PY-08, FR-UI-02). */
export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

/** JSON with object keys sorted, so equal payloads always give the same fingerprint. */
export function stableStringify(value: unknown): string {
  return JSON.stringify(value, (_key, v: unknown) =>
    v && typeof v === 'object' && !Array.isArray(v)
      ? Object.fromEntries(
          Object.entries(v as Record<string, unknown>).sort(([a], [b]) => a.localeCompare(b)),
        )
      : v,
  )
}
