# Udvash/Unmesh Fee & Due Ledger

[![CI](https://github.com/zunaedsazzad/Onnorokom_Student_Fee_and_Due_Ledger/actions/workflows/ci.yml/badge.svg)](https://github.com/zunaedsazzad/Onnorokom_Student_Fee_and_Due_Ledger/actions/workflows/ci.yml)

A fee and due ledger for a coaching network with many branches. It covers admissions, gap-free
money receipts, payment reversals, and a daily collection report that never changes after the fact.

| Document | What it holds |
| --- | --- |
| [Functional requirements](./Udvash%20Unmesh%20Fee%20%26%20Due%20Ledger%20%E2%80%94%20Functional%20Requirements.md) | FR / BR / NFR IDs used throughout the code, tests and commits |
| [Implementation plan](./docs/IMPLEMENTATION_PLAN.md) | Phases, data model, API conventions, error codes, progress tracker |
| [DECISIONS.md](./DECISIONS.md) | Assumptions, trade-offs, what changes in production |
| [AI_USAGE.md](./AI_USAGE.md) | How AI was used, where it was wrong, how that was caught |

## Stack

| Part | Tech |
| --- | --- |
| Backend | C# / .NET 10 (ASP.NET Core minimal APIs), EF Core + Npgsql, FluentValidation, Serilog |
| Database | PostgreSQL 17, the source of truth for money and receipt serials |
| Cache | Redis 7: reference-data cache and idempotency fast path. The app stays correct without it |
| Frontend | React 19 + TypeScript, Vite, React Router, TanStack Query, react-hook-form + zod |
| Tests | xUnit + Testcontainers (real PostgreSQL and Redis) + Respawn; Vitest + Testing Library + MSW |

## Repository layout

```
backend/
  src/
    FeeLedger.Domain/          Money, fee and Dhaka-time rules. No dependencies.
    FeeLedger.Application/     Use-case handlers, validators, ports (IAppDbContext, ICacheService, ...).
    FeeLedger.Infrastructure/  EF Core DbContext + migrations, Redis adapters, DB error translation.
    FeeLedger.Api/             HTTP host: endpoint modules, problem+json errors, correlation ids.
  tests/
    FeeLedger.UnitTests/         Pure rule tests.
    FeeLedger.IntegrationTests/  The real API against Testcontainers PostgreSQL + Redis.
frontend/
  src/
    app/        Providers, router, layout (branch dropdown in the top bar)
    features/   One folder per feature: types, API hooks, zod schema, components
    pages/      Route-level screens
    shared/     API client, form/table/dialog primitives, money and Dhaka-time helpers
contracts/      Golden fee-calculation vectors shared by backend and frontend tests
docs/           Implementation plan
docker-compose.yml   PostgreSQL + Redis + API + web, started with one command
```

Backend dependencies point inward only: `Api → Infrastructure → Application → Domain`.

## Prerequisites

- Docker with Compose v2, for the one-command start and for integration tests.
- For local development: .NET SDK 10.0.115 or newer (see `backend/global.json`) and Node.js 22+.

## Run everything with Docker

```bash
cp .env.example .env   # optional: change ports or credentials
docker compose up --build
```

| What | URL |
| --- | --- |
| UI | <http://localhost:5173> |
| API | <http://localhost:8080> (OpenAPI UI at `/scalar` in Development) |
| Health | <http://localhost:8080/health> (PostgreSQL + Redis), `/health/live` (process only) |

Migrations run automatically when the API starts. If a port is already taken on your machine, set
`API_PORT`, `WEB_PORT`, `POSTGRES_PORT` or `REDIS_PORT` in `.env`. Also set `VITE_API_BASE_URL` to
match `API_PORT`.

### Demo data

In Development (the Docker default) the API fills an **empty** database with demo data on start:

- Branches 001 Farmgate, 002 Mirpur and 003 Chattogram GEC.
- *HSC 2027 Academic* and *Medical Admission 2027* with their courses.
- 20 students with mixed discounts, 21 payments yesterday and today across the branches, and two
  reversals made today. Both days have a collection report.

The seed goes through the same validators and handlers as the API, so every rule applies. It never
runs over existing data. To start fresh, run `docker compose down -v` (this deletes the database
volume) and then `docker compose up`. Set `Database__SeedDemoData=false` to start empty.

On a brand-new database the API log shows two `ERR` lines for `__ef_migrations_history`: EF Core
looks for its history table before the first migration creates it. They are harmless.

## Run locally with hot reload

Start PostgreSQL and Redis:

```bash
docker compose up -d postgres redis
```

Start the API on <http://localhost:8080>:

```bash
cd backend && dotnet run --project src/FeeLedger.Api
```

Start the UI on <http://localhost:5173>:

```bash
cd frontend && npm install && npm run dev
```

## Configuration

| Variable | Used by | Default (dev) |
| --- | --- | --- |
| `ConnectionStrings__Postgres` | API | `Host=localhost;Port=5432;Database=feeledger;Username=feeledger;Password=feeledger;Gss Encryption Mode=Disable` |
| `ConnectionStrings__Redis` | API | `localhost:6379` |
| `Cors__AllowedOrigins__0` | API | `http://localhost:5173` |
| `Database__MigrateOnStartup` | API | `true` |
| `Database__SeedDemoData` | API | `true` in Development: fill an empty database with demo data |
| `ASPNETCORE_URLS` / `Urls` | API | `http://0.0.0.0:8080` |
| `VITE_API_BASE_URL` | Frontend (build time) | `http://localhost:8080` |

## Tests

Backend unit and integration tests (Docker must be running):

```bash
cd backend && dotnet test
```

Frontend tests:

```bash
cd frontend && npm test
```

Other frontend checks: `npm run typecheck`, `npm run lint`, `npm run build`. CI runs all of these,
plus a Docker image build, on every push.

### How the integration tests work

- One PostgreSQL and one Redis container are shared by the whole test run.
- Before each test, Respawn empties the database (the schema stays), Redis is flushed, and the API
  clock (`TimeProvider`) is reset to 10 Dec 2026, 12:00 Dhaka.
- Tests can move the clock to probe Dhaka day boundaries.

### Fee rules: one set of answers for server and browser

`contracts/fee-calculation.vectors.json` holds the expected discount, split and payable for the
brief's examples and edge cases. The C# `FeeCalculator` and the browser's `fees.ts` (used for the
live admission preview) are both tested against it, so they cannot drift apart. The admission
integration tests also run every case through `POST /students` (DECISIONS D-30, D-31, D-32).

## Database migrations

The `dotnet-ef` tool is pinned in `backend/dotnet-tools.json`.

```bash
cd backend && dotnet tool restore
```

```bash
cd backend && dotnet ef migrations add <Name> --project src/FeeLedger.Infrastructure --startup-project src/FeeLedger.Api --output-dir Persistence/Migrations
```

## API at a glance

The full contract with request and response shapes is the OpenAPI document at `/openapi/v1.json`
(browsable at `/scalar` in Development).

| Method and path | What it does |
| --- | --- |
| `POST /branches`, `GET /branches`, `GET /branches/{id}` | Create and list branches |
| `POST /programs`, `GET /programs`, `GET /programs/{id}` | Create a program with its courses; list them |
| `PATCH /courses/{id}`, `GET /courses/{id}/fee-history` | Change a course fee (new admissions only); its history |
| `POST /students`, `GET /students`, `GET /students/{id}` | Admit; search, filter and page; the full ledger |
| `POST /students/{id}/payments` | Take a payment (needs `Idempotency-Key`) |
| `POST /payments/{id}/reversal` | Reverse a payment once (needs `Idempotency-Key`) |
| `GET /payments/{id}` | Receipt data |
| `GET /branches/{id}/collections?date=` | Daily collection report; `&format=csv` downloads it |
| `GET /branches/{id}/due-report?asOf=` | What the branch's students owe, by program; `asOf` optional |
| `GET /health`, `GET /health/live` | PostgreSQL and Redis health; process only |

Request bodies are limited to 64 KB (413 `REQUEST_TOO_LARGE`). Every response carries
`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`; the
UI's nginx adds a Content-Security-Policy that allows calls only to the configured API.

## Taking a payment through the API

`POST /students/{studentId}/payments` **requires an `Idempotency-Key` header**: a new unique value
(a UUID is fine) for each payment, and the same value again only when retrying that payment.
Without it the API answers 400 `IDEMPOTENCY_KEY_REQUIRED`.

```bash
curl -i http://localhost:8080/students/<studentId>/payments \
  -H 'Content-Type: application/json' \
  -H "Idempotency-Key: $(uuidgen)" \
  -d '{"amount": 5000, "branchId": "<branchId>"}'
```

- **201:** `{ payment, receiptNo, due }` and `Location: /payments/{id}`.
- **Same key, same body again:** 200 with the identical response and no second payment.
- **Same key, different body:** 422 `IDEMPOTENCY_KEY_REUSED`.
- **More than the due:** 422 `AMOUNT_EXCEEDS_DUE`.

`receivedAt` is optional; when sent it needs an offset (`2026-12-10T11:30:00+06:00`) and may be at
most one day back in Dhaka time. `GET /payments/{id}` returns the receipt data. See DECISIONS
D-39 to D-44.

`POST /payments/{paymentId}/reversal` with `{"reason": "Wrong student selected", "branchId": "…"}`
undoes a payment once (the reason needs at least 5 characters). It needs its own
`Idempotency-Key` with the same replay rules; a second reversal of the same payment returns 409
`PAYMENT_ALREADY_REVERSED`. See D-46 and D-47.

## Daily collection report

`GET /branches/{branchId}/collections?date=2026-12-10` returns that branch's payments and
reversals for one Dhaka day with totals (no `date` means today in Dhaka). Add `&format=csv` to
download it as a spreadsheet. A reversal shows up on the day it was made, under the branch that
took the original payment, so a printed report for a past day never changes. See D-49 to D-51.

## Branch due report

`GET /branches/{branchId}/due-report` shows what students admitted at that branch still owe, by
program, counting payments taken at any branch. Add `?asOf=2026-12-10` for the position at the end
of that Dhaka day (payments by received time, reversals by when they were made). In the UI,
clicking a program opens the student list filtered to that branch, program and due > 0. See D-55
and D-56.

## API errors

Every error is RFC 7807 `application/problem+json` with a stable `code`, a plain-language `detail`,
optional per-field `errors`, and a `traceId` that equals the request's `X-Correlation-Id`. The full
code list is in the [implementation plan](./docs/IMPLEMENTATION_PLAN.md#34-error-code-catalogue).

## Load test results

To be filled in by phase P11 (FR-LT-01..05).
