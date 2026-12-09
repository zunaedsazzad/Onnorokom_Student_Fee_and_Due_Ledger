# Decisions

Assumptions, trade-offs and what would change in production. Grows as features land.

## Architecture

- **Clean architecture, four backend projects** (`Domain`, `Application`, `Infrastructure`, `Api`).
  Money and time rules live in `Domain` with no framework dependencies so they are unit-testable in
  isolation; persistence and Redis are adapters behind ports.
- **Minimal APIs grouped into endpoint modules** (`IEndpointModule`), discovered at startup. Each
  feature owns its routes; `Program.cs` never changes when a feature is added.
- **.NET 10** satisfies the brief's ".NET 8+" and is the current LTS.
- **Errors are RFC 7807 problem+json** with a stable `code` and a plain-language `detail`
  (`GlobalExceptionHandler`). Expected failures are typed exceptions (`BadRequestException` 400,
  `NotFoundException` 404, `ConflictException` 409, `BusinessRuleException` 422).
- **Correlation id** per request (`X-Correlation-Id`, echoed back, attached to every log line).
- **Warnings are errors** and analyzers run at `latest-recommended`; package versions are managed
  centrally in `Directory.Packages.props`.

## Data and consistency

- PostgreSQL is the only source of truth for money and receipt serials. Redis is a best-effort cache
  (`RedisCacheService` swallows Redis failures); the Redis health check reports `Degraded`, not
  `Unhealthy`, because the app stays correct without it.
- `EnableRetryOnFailure` is **off**: money writes use explicit transactions with row locks, and a
  blind retry strategy would require wrapping every unit of work in an execution strategy.
- Migrations run on startup; EF Core's migration lock makes concurrent instance start-up safe.
- Snake_case table/column names (`EFCore.NamingConventions`) so hand-written SQL (row locks, the
  load-test check script) stays readable.

## Time

- All instants are stored as UTC `timestamptz`. Dhaka day boundaries are computed by
  `DhakaTime.DayRangeUtc` as a half-open UTC range so indexes on `received_at` stay usable.
- The API container runs with `TZ=America/New_York` on purpose to prove nothing depends on the
  server's time zone.

## Open decisions (from the requirements doc)

See "Decisions to record in DECISIONS.md" in the requirements document; each will be recorded here
when the related feature is implemented.
