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
| Frontend | React 19 + TypeScript, Vite, React Router, TanStack Query, react-hook-form + zod; one plain CSS file from the design handoff in `designs/` (light and dark themes, fonts from Google Fonts); English and বাংলা interface (D-59); `qrcode` for the receipt QR code |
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

In Development (the Docker default) the API fills an **empty** database with two weeks of
Udvash/Unmesh history, replayed day by day up to the moment it starts:

- **8 branches:** 001 Farmgate, 002 Mirpur, 003 Dhanmondi, 004 Uttara, 005 Chattogram GEC,
  006 Rajshahi, 007 Sylhet, 008 Khulna.
- **5 programs** with their courses: Udvash SSC 2027 Academic, Udvash HSC 2027 Academic, Unmesh
  Medical Admission 2027, Udvash Engineering Admission 2027, Udvash Varsity Ka Unit 2027.
- **3 course fee changes** mid-way, so students admitted before them keep the old fee (see a
  course's fee history).
- **About 100 students** with these cases:
  - discounts from 0 to 50%, plus one full scholarship;
  - some names in Bangla;
  - siblings sharing a mobile (the warning);
  - some never paid, some partly paid, some fully paid.
- **About 150 payments** on every day of the fortnight, today included (even before office hours):
  - most at the admission branch, some at another;
  - a few entered the next morning with yesterday's received time.
- **About 10 reversals** a few hours to three days after the payment, some made at another branch.

Every day has a collection report, and every branch has a due report.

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
| `POST /students`, `GET /students`, `GET /students/{id}` | Admit; search, filter and page (`&format=csv` exports every match); the full ledger |
| `POST /students/{id}/payments` | Take a payment (needs `Idempotency-Key`); optional `method`, `transactionId`, `cashierId` |
| `POST /payments/{id}/reversal` | Reverse a payment once (needs `Idempotency-Key`) |
| `GET /payments/{id}` | Receipt data |
| `GET /branches/{id}/collections?date=` | Daily collection report, split by payment method; `&format=csv` downloads it |
| `GET /branches/{id}/due-report?asOf=` | What the branch's students owe, by program; `asOf` optional; `&format=csv` downloads it |
| `GET /branches/{id}/cashiers`, `POST /branches/{id}/cashiers` | The branch's cashier list (named on payments, reversals and receipts) |
| `GET /audit-log?entityType=&entityId=&page=` | Read-only audit log of every insert and update, with old and new values |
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

One command runs it (needs Docker; pulls the `grafana/k6:0.54.0` image on first use):

```bash
./loadtest/run.sh
```

It starts its own stack (two API instances behind nginx, PostgreSQL, Redis, k6), runs five
scenarios **at the same time** for 3 minutes, checks the database, times search at 100k students,
writes `loadtest/results/<run>.md` and removes the stack. Method and limits: DECISIONS D-57.

**Run `20261211T213236Z`** ([full report](./loadtest/results/20261211T213236Z.md)), re-run in P13
after the P12 changes to the payment path (audit rows, payment method, cashier). The first run,
before P12, is kept in [`20261210T205100Z`](./loadtest/results/20261210T205100Z.md); its numbers
were within a few milliseconds of these.

- **Machine:** Intel i5-1235U laptop (12 threads), 15 GB RAM, Linux, Docker 29. Everything,
  including k6, on this one machine.
- **Instances:** 2 API instances behind nginx round-robin. They served 1,574 and 1,567 requests;
  0 server errors.
- **Throughput:** 10 payments/s (600/min, target 500/min) for 3 minutes, with the other four
  scenarios running alongside.

| Scenario | Requests | p50 | p95 | p99 |
| --- | ---: | ---: | ---: | ---: |
| Payments across 3 branches, 300 students | 1,801 | 21 ms | **34 ms** (target < 300) | 37 ms |
| 50 cashiers paying one student at once | 200 | 108 ms | 272 ms | 323 ms |
| Failing requests (~20% of traffic) | 451 | 8 ms | 19 ms | 24 ms |
| Same key sent 5x at once (30 times) | 150 | 14 ms | 119 ms | 136 ms |
| 10 reversals of one payment at once (21 times) | 231 | 13 ms | 94 ms | 118 ms |

The one-student scenario queues 50 requests on one row lock on purpose, so it is slower and is not
held to the 300 ms target.

| Outcome | Count | Expected |
| --- | ---: | --- |
| Payment 201 | 1,882 | |
| Payment 200 (replay of the same key) | 120 | 4 per duplicate batch × 30 |
| Reversal 201 | 21 | 1 per batch × 21 |
| 409 `PAYMENT_ALREADY_REVERSED` | 189 | 9 per batch × 21 |
| 422 `AMOUNT_EXCEEDS_DUE` | 279 | over-due requests, plus the one-student scenario once the due ran out |
| 400 `VALIDATION_FAILED` (`1500.5`) | 123 | |
| 400 `RECEIVED_AT_IN_FUTURE` | 109 | |
| 404 `STUDENT_NOT_FOUND` | 110 | |
| 5xx or anything unexpected | **0** | |

Every k6 check passed: every duplicate batch had one 201, four replays and one receipt number;
every reversal batch had one 201 and nine 409s; the one student ended with paid exactly equal to
payable (30 × ৳500 = ৳15,000).

**Database checks after the run (`loadtest/checks.sql`): 0 violations.**

| Branch | Payments | Max serial | Counter | Result |
| --- | ---: | ---: | ---: | --- |
| 101 | 576 | 576 | 576 | gap-free |
| 102 | 663 | 663 | 663 | gap-free |
| 103 | 643 | 643 | 643 | gap-free |

No duplicate receipt numbers, every receipt number is branch code + serial, no student paid more
than payable, every student's paid total equals payments minus reversals, at most one reversal per
payment, and no idempotency key used twice.

**Search at 100k students (NFR-06):** `GET /students?q=rahim` 53 ms, `q=Ayesha Kabir` 21 ms,
`q=0170000` (mobile) 35 ms, measured end to end through the load balancer. PostgreSQL runs the
name and mobile searches on the trigram indexes (`ix_students_name_trgm`, `ix_students_mobile_trgm`)
in 6–12 ms.
