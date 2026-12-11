# Implementation Plan — Udvash/Unmesh Fee & Due Ledger

Companion to [the functional requirements](../Udvash%20Unmesh%20Fee%20%26%20Due%20Ledger%20%E2%80%94%20Functional%20Requirements.md).
Requirement IDs (FR-, BR-, NFR-, EX-) refer to that document.

- **Start:** 10 Dec 2026 (scaffold committed as `0357ac7`)
- **Deadline:** 12 Dec 2026, 11:59:59 PM. Only commits pushed before then count.
- **Code freeze target:** 12 Dec, 8:00 PM, so a fresh-clone check and submission fit in the time left.

---

## 1. How we work

### 1.1 Priority order

1. **Must** requirements from the brief (P1–P8). Nothing else starts until these work end to end.
2. **Should** FRs that sit inside those modules (fee history, live preview, paging, pay full due,
   printable receipt, CSV, toasts). They are built inside the same phase because the schema and
   screens are already open there.
3. **Brief bonuses:** due report (P10), then load test (P11).
4. **EX extras** (P12), time-boxed, behind a hard cut line.

### 1.2 Loop for every phase

1. Implement the backend: domain, application handler, persistence and migration, then the endpoint.
2. Write tests at the same time: unit tests for rules, integration tests for the HTTP contract and DB
   behaviour.
3. Implement the frontend screen, then do a manual smoke test in the browser.
4. Run the quality gates (§1.3).
5. Update `DECISIONS.md` and `AI_USAGE.md` (§9), and tick this plan's tracker (§2).
6. Commit in small steps (§1.4) and **push at the end of every phase**, so progress is timestamped
   on GitHub well before the deadline.

### 1.3 Definition of Done (each phase)

- [ ] `cd backend && dotnet build` passes with zero warnings (warnings count as errors).
- [ ] `cd backend && dotnet test` is green: unit tests plus integration tests on Testcontainers.
- [ ] `cd frontend && npm run typecheck && npm run lint && npm test && npm run build` is green.
- [ ] The feature works **from the UI** (FR-UI-01), and error paths show plain-language messages
      (FR-UI-04).
- [ ] Every Must ID in the phase is covered by at least one automated test.
- [ ] `DECISIONS.md` and `AI_USAGE.md` are updated, and the phase is ticked in §2.
- [ ] CI is green on the pushed commit, once P0 has added CI.

### 1.4 Commit conventions

- Use Conventional Commits: `feat(scope): …`, `fix`, `test`, `refactor`, `docs`, `chore`, `perf`.
- Each commit body lists the requirement IDs it covers, e.g. `Covers: FR-PY-01..08, BR-08`.
- Make 2–5 commits per phase, each one building and passing tests. Never squash: the brief rewards
  incremental history.

---

## 2. Progress tracker

| Phase | Scope | Day | Size | Status |
| --- | --- | --- | --- | --- |
| P0 | Feature foundation (CI, test infra, shared primitives, docs restore) | 10 Dec | M | ☑ done (CI pending first push) |
| P1 | Branches + branch dropdown | 10 Dec | S | ☑ done |
| P2 | Programs, courses, fee change + history | 10 Dec | M | ☑ done |
| P3 | Fee calculation engine (C# + TS, shared test vectors) | 10 Dec | S | ☑ done |
| P4 | Admission | 10–11 Dec | M | ☑ done |
| P5 | Student list + student details (read side) | 11 Dec | M | ☑ done |
| P6 | Payments + gap-free receipts + idempotency | 11 Dec | L | ☑ done |
| P7 | Reversals | 11 Dec | S | ☑ |
| P8 | Daily collection report | 11 Dec | M | ☑ |
| P9 | Delivery hardening, demo seed, UI audit | 12 Dec AM | M | ☑ |
| P10 | Bonus: branch due report | 12 Dec AM | S | ☑ |
| P11 | Bonus: load test on 2 instances + SQL checks | 12 Dec PM | M | ☑ |
| P12 | Stretch EX features (time-boxed) | 12 Dec PM | — | ☑ EX-10, 03, 02, 12, 05; EX-06 in DECISIONS |
| P13 | Final verification + submission | 12 Dec evening | S | ☐ |

**Cut lines**

- 11 Dec, midnight: if P8 is not done, drop P12 completely and shrink P9 to seed data plus README.
- 12 Dec, 4:00 PM: stop P12 wherever it stands. Anything unfinished goes into DECISIONS
  "What I would add in production".
- 12 Dec, 8:00 PM: code freeze. Only docs and fixes for P13 findings after this point.

---

## 3. Architecture conventions (locked before feature work)

### 3.1 Backend layout

```
FeeLedger.Domain/              pure C#, no packages
  Branches/      Branch, BranchCode (value object, 001–999)
  Programs/      AcademicProgram, Course, CourseFeeChange      ← not "Program": clashes with ASP.NET Program
  Students/      Student, StudentCourse, MobileNumber (normalise +880 → 01XXXXXXXXX)
  Ledger/        Payment, Reversal, ReceiptNumber (code + 7-digit serial)
  Fees/          FeeCalculator, FeeBreakdown (BR-04..06)
  Time/          DhakaTime (done)
FeeLedger.Application/
  Abstractions/  IAppDbContext, ITransactionRunner, ILedgerLocks, ICacheService, IIdempotencyCache
  Features/<Feature>/<UseCase>/   Request · Validator · Handler · Response
FeeLedger.Infrastructure/
  Persistence/   FeeLedgerDbContext, Configurations/, Migrations/, LedgerLocks (raw SQL),
                 DbExceptionTranslator (23505 → 409 by constraint name), Seeding/
  Caching/       RedisCacheService (done), RedisIdempotencyCache
FeeLedger.Api/
  Endpoints/     one IEndpointModule per feature: bind → validate → handler → TypedResults
```

**Rules**

- **Handlers:** one handler class per use case, registered by assembly scan. No MediatR: its licence
  changed, and plain handlers are simpler to read and test.
- **Database access:** `Application` references EF Core and uses `IAppDbContext` (DbSets plus
  `SaveChangesAsync`). Row locks and the receipt counter stay behind `ILedgerLocks`, implemented
  with raw SQL in Infrastructure, so the locking SQL lives in exactly one file.
- **Endpoints stay thin.** They contain no business logic, only the mapping from a handler result to
  an HTTP result.
- **Paths:** the brief's exact paths, with no `/api` prefix. Create endpoints return `201` with a
  `Location` header.

### 3.2 Frontend layout

```
src/features/<feature>/
  types.ts      DTOs mirroring the API
  api.ts        query keys + useQuery/useMutation hooks
  schema.ts     zod schema = client mirror of server validation (NFR-09)
  components/   feature components
src/pages/      route screens composing features
src/shared/
  ui/           Button (pending lock), Field, Select, Dialog (<dialog>), DataTable, Pagination,
                Money, DateTime, EmptyState, ErrorMessage, ErrorBoundary, toast
  lib/          fees.ts (BR-04..06 mirror), money.ts, time.ts, dhakaInput.ts, idempotency.ts
  hooks/        useIdempotencyKey, useApiMutation (toasts + server field errors → form)
```

Added libraries: `react-hook-form`, `zod`, `@hookform/resolvers`, and `msw` (dev only, to mock the
API in component tests).

### 3.3 Cross-cutting decisions

| Topic | Decision |
| --- | --- |
| Money in requests | DTO fields are `decimal`, and the validator requires a whole number. This gives `1500.50` a **field-level 400** ("Amount must be whole taka") instead of a generic JSON error. Money is converted to `long` before it reaches the domain (BR-01). |
| Money in DB | `bigint` everywhere; `numeric(5,2)` for `discount_percent` (BR-02). |
| Discount maths | Integer basis points (`percent × 100`). The total uses `decimal` with `MidpointRounding.AwayFromZero` (BR-04). Per-course split uses largest remainder; ties go to the larger fee, then to the earlier course (BR-06). |
| Times out | A global JSON converter writes every `DateTimeOffset` in Dhaka offset (`2026-12-10T11:30:00+06:00`): unambiguous and readable. Stored as UTC `timestamptz` (BR-09). |
| Times in | `receivedAt` must carry an explicit offset. The UI builds it from a `datetime-local` value **as Dhaka time** with string maths, never `new Date(local)`, so the cashier PC's time zone cannot leak in (FR-UI-03). |
| IDs | UUID v7 (`Guid.CreateVersion7`): sortable and index-friendly. |
| Branch input | `branchId` in the JSON body for admission, payment and reversal. It is validated to exist and returns 404 if unknown. |
| Idempotency | `Idempotency-Key` header **required** on POST payment and reversal (400 `IDEMPOTENCY_KEY_REQUIRED`), 1–64 chars. The DB unique column is the truth; Redis caches the response for 24 h as the fast path. Same key with the same payload returns the original response (status `200`). Same key with a different payload returns 422 `IDEMPOTENCY_KEY_REUSED`. |
| Locks | Always lock the student row (`FOR UPDATE`) first, then the branch counter (`UPDATE … RETURNING`). Never use a DB `SEQUENCE` or Redis `INCR` for receipts. |
| Paid amount | `students.paid_amount` is denormalised and kept in the **same locked transaction** as each payment or reversal. A `CHECK (paid_amount BETWEEN 0 AND total_payable)` makes over-collection impossible even through a code bug (NFR-01). `due` is a generated column, so list sort and filter can use an index. |
| Errors | problem+json with a `code` from the catalogue (§3.4). Unique violations are translated by constraint name, so races still return a clean 409. |
| Cache | Redis caches only `GET /branches`, `GET /programs` and idempotency responses. Keys are invalidated **after commit**. Redis down means slower, never wrong (NFR-05). |

### 3.4 Error code catalogue

| Code | HTTP | Raised when |
| --- | --- | --- |
| `VALIDATION_FAILED` | 400 | Field validation; `errors` holds per-field messages |
| `BAD_REQUEST` | 400 | Malformed JSON or a wrong type |
| `IDEMPOTENCY_KEY_REQUIRED` | 400 | Missing or invalid `Idempotency-Key` header |
| `RECEIVED_AT_IN_FUTURE` | 400 | `receivedAt` later than server time (BR-10) |
| `INVALID_DATE` | 400 | Bad `date` / `asOf` query value |
| `BRANCH_NOT_FOUND`, `PROGRAM_NOT_FOUND`, `COURSE_NOT_FOUND`, `STUDENT_NOT_FOUND`, `PAYMENT_NOT_FOUND` | 404 | Referenced resource missing |
| `BRANCH_NAME_TAKEN`, `BRANCH_CODE_TAKEN`, `PROGRAM_NAME_TAKEN` | 409 | Duplicate |
| `PAYMENT_ALREADY_REVERSED` | 409 | Second reversal (FR-RV-02) |
| `COURSE_NOT_IN_PROGRAM` | 422 | Admission picks a course from another program |
| `AMOUNT_EXCEEDS_DUE` | 422 | "Amount 8000 is more than the current due of 7300." |
| `RECEIVED_AT_TOO_OLD` | 422 | Older than the backdating limit (BR-14) |
| `IDEMPOTENCY_KEY_REUSED` | 422 | Same key with a different payload |
| `RECEIPT_SERIES_EXHAUSTED` | 422 | Branch passed serial 9,999,999 |
| `REGISTRATION_SERIES_EXHAUSTED` | 422 | Branch passed 99,999 admissions in one Dhaka year (FR-AD-09) |

---

## 4. Data model

```mermaid
erDiagram
  branches ||--|| branch_receipt_counters : "receipt serial"
  branches ||--o{ students : "admits"
  branches ||--o{ payments : "collects"
  programs ||--|{ courses : "contains"
  courses ||--o{ course_fee_changes : "fee history"
  programs ||--o{ students : "enrols"
  students ||--|{ student_courses : "fee snapshot"
  courses ||--o{ student_courses : "snapshotted from"
  students ||--o{ payments : "pays"
  payments ||--o| reversals : "reversed by"
```

```text
branches                 id, name, code smallint UNIQUE CHECK 1..999, created_at
                         UNIQUE (lower(name))
branch_receipt_counters  branch_id PK/FK, last_serial bigint CHECK 0..9999999      -- created with the branch
programs                 id, name, created_at                     UNIQUE (lower(name))
courses                  id, program_id FK, name, fee bigint CHECK >= 0, position, created_at, updated_at
                         UNIQUE (program_id, lower(name))
course_fee_changes       id, course_id FK, old_fee, new_fee, changed_at          INDEX (course_id, changed_at)
students                 id, registration_no UNIQUE, name, mobile, program_id FK, admission_branch_id FK,
                         discount_percent numeric(5,2) CHECK 0..100,
                         total_fee, total_discount, total_payable bigint,
                         paid_amount bigint CHECK (paid_amount BETWEEN 0 AND total_payable),
                         due bigint GENERATED ALWAYS AS (total_payable - paid_amount) STORED,
                         admitted_at timestamptz
                         GIN trgm (lower(name)), GIN trgm (mobile), (program_id, mobile),
                         (admission_branch_id, program_id), (due), (admitted_at)
student_courses          id, student_id FK, course_id FK, position, course_name (snapshot),
                         fee, discount, payable bigint                UNIQUE (student_id, course_id)
payments                 id, student_id FK, branch_id FK, serial bigint, receipt_no char(10) UNIQUE,
                         amount bigint CHECK > 0, received_at, recorded_at, due_after bigint,
                         idempotency_key UNIQUE, request_fingerprint
                         UNIQUE (branch_id, serial), INDEX (student_id), INDEX (branch_id, received_at)
reversals                id, payment_id FK UNIQUE, student_id FK, payment_branch_id FK, reversing_branch_id FK,
                         amount bigint, reason text CHECK length >= 5, reversed_at, due_after bigint,
                         idempotency_key UNIQUE, request_fingerprint
                         INDEX (payment_branch_id, reversed_at), INDEX (reversed_at)
branch_registration_counters (P4, Could)  branch_id, year smallint, last_serial   PK (branch_id, year)
```

- **No UPDATE or DELETE paths exist for `payments` and `reversals`.** They are append-only (BR-11,
  FR-PY-06).
- **`due_after`** snapshots the due right after the write. Idempotent replays return exactly the
  original response, and receipts can print "Due after this payment".
- **`payment_branch_id` is denormalised onto `reversals`**, so the collection report's reversal
  query stays a single index range scan (BR-13).

---

## 5. Phases — Must path

### P0 — Feature foundation

**Goal:** make every later phase cheap and consistent. No user-visible features yet.

**Backend**

- Add `IAppDbContext`, `ITransactionRunner`, and handler registration by assembly scan.
- Add the `ValidationFilter<T>` endpoint filter: FluentValidation, mapped to 400 `VALIDATION_FAILED`
  with camelCase field keys.
- Add the `DbExceptionTranslator` (Infrastructure), consulted by `GlobalExceptionHandler`. It maps
  23505 to 409 by constraint name and 23514 to 422 or 500.
- Add the Dhaka `DateTimeOffset` JSON converter, and require an offset on input.
- Add validator extensions `.WholeTaka()`, `.MaxTwoDecimals()` and `.BangladeshiMobile()`, and the
  `PageRequest`/`PagedResult<T>` types.
- Extend `ErrorCodes` with the full catalogue (§3.4).
- First migration `0001_Init`: `CREATE EXTENSION IF NOT EXISTS pg_trgm`.

**Tests**

- Add `Respawn` (reset the DB between tests) and a settable `TestClock` swapped into `ApiFactory`
  (the library `FakeTimeProvider` cannot move backwards, which day-boundary tests need).
- Add a `TestApi` helper with typed calls (`CreateBranchAsync`, `AdmitAsync`, `PayAsync`, …), so
  tests read like scenarios.

**Frontend**

- Shared UI primitives (§3.2).
- `useIdempotencyKey(payload)`: the key stays the same while the payload is unchanged (a safe retry
  after a network error) and renews when the payload changes or after success.
- `useApiMutation`: success and error toasts; maps `fieldErrors` to `setError`.
- `dhakaInput.ts`: converts between `datetime-local` and `+06:00` ISO.
- MSW test server.

**DevOps**

- `.github/workflows/ci.yml` with two jobs:
  - backend: .NET 10, `dotnet test` (Testcontainers works on `ubuntu-latest`)
  - frontend: `npm ci`, typecheck, lint, test, build
- **Restore `README.md`.** It is currently a one-line stub; bring back prerequisites, env vars,
  run and test commands, and layout.
- Local machine: fix Docker bridge networking, which has no outbound internet today, so
  `docker compose up --build` works. Until then, build images with `docker build --network host`.
  Reviewers' machines are not affected.

**Docs:** DECISIONS D-01…D-06 (architecture, handlers without MediatR, `IAppDbContext`, error
catalogue, Dhaka JSON times, CI). AI_USAGE: back-fill the scaffold row and its known mistakes
(§9.3), plus prompt-log entries 1–2.

**Commits**

1. `chore(ci): GitHub Actions for backend and frontend`
2. `feat(api): validation filter, db error translation, Dhaka JSON times`
3. `test(api): Respawn reset, fake clock and scenario helpers`
4. `feat(web): form, dialog and table primitives; idempotency hook`
5. `docs: restore README; seed DECISIONS and AI_USAGE`

**Done when** CI is green on GitHub and probe-endpoint tests prove the 400/409/500 shapes.

---

### P1 — Branches (FR-BR-01..05, NFR-05 cache)

**Database:** `branches`, `branch_receipt_counters`. The counter row is inserted in the **same
transaction** as the branch.

**API**

- `POST /branches` takes `{ name, code: "001" }` and returns `201 { id, name, code, createdAt }`.
- `GET /branches` lists branches ordered by code. It is cached as `branches:all` (TTL 10 min) and
  invalidated after a create commits.

**Rules**

- Names are trimmed with inner whitespace collapsed. Uniqueness is case-insensitive (unique index on
  `lower(name)`).
- `code` must match `^\d{3}$` and not be `000`. It is stored as `smallint` and returned zero-padded.
- A pre-check gives a friendly 409; the unique constraint is the race-safe backstop.

**Frontend**

- Setup page, Branches section: a form and a table.
- A successful create invalidates the `branches` query, so the top dropdown updates at once
  (FR-BR-04).
- A server 409 shows next to the right field.
- FR-BR-05 gating already exists (`RequireBranch`).

**Tests**

- Create and list.
- Duplicate name in different case returns 409 `BRANCH_NAME_TAKEN`; duplicate code returns 409
  `BRANCH_CODE_TAKEN`.
- `code: "0a1"` and `"000"` return 400 with `errors.code`.
- A counter row exists after create.
- A newly created branch is listed immediately (cache invalidated).

**Docs:** D: receipt format and branch-code range (999 branches × 9,999,999 receipts); branch code
as a 3-char string in the API; Redis keys and TTLs.

**Commits:** `feat(branches): create/list with unique name and code`,
`feat(web): setup screen branch management`.

---

### P2 — Programs and courses (FR-PG-01..06, fee history API)

**Database:** `programs`, `courses`, `course_fee_changes`.

**API**

- `POST /programs` takes `{ name, courses: [{ name, fee }] }`. It is one transaction: all or
  nothing (FR-PG-01).
- `GET /programs` returns programs with courses (ordered by `position`) and current fees. Cached as
  `programs:all`.
- `PATCH /courses/{id}` takes `{ fee }` and returns `200` with the course. A `course_fee_changes`
  row is written in the same transaction. Same fee means a no-op with no history row (FR-PG-04/05).
- `GET /courses/{id}/fee-history` (Could; trivial once the table exists).

**Rules:** at least one course and at most 50; course names unique within the program (validator
plus index); fee is a whole number between 0 and 10,000,000.

**Frontend**

- Program form with dynamic course rows (`useFieldArray`).
- Program list with courses, inline "Change fee", and a fee-history list under each course
  (FR-PG-05).

**Tests**

- One invalid course leaves nothing created (atomicity).
- Duplicate course names in a request return 400; a duplicate program name returns 409.
- PATCH an unknown course returns 404.
- History is recorded; the same-fee no-op writes no row.
- The cache is invalidated after PATCH.

**Docs:** D: course-name uniqueness scope, same-fee no-op, history semantics.

**Commits:** `feat(programs): create/list programs with courses`, `feat(courses): fee change with
history`, `feat(web): program and fee management`.

---

### P3 — Fee calculation engine (BR-01..BR-07)

**Domain:** `FeeCalculator.Calculate(lines[(courseId, fee)], discountPercent) → FeeBreakdown`
(per-line fee, discount and payable, plus totals).

- `totalDiscount = round_half_up(totalFee × bps / 10_000)`, with `bps = discountPercent × 100`.
- Per-course split: `floor(D × feeᵢ / totalFee)`, then hand out the leftover taka by largest
  remainder (ties: larger fee, then earlier course). When `totalFee = 0`, everything is zero.

**Shared golden vectors:** `contracts/fee-calculation.vectors.json` is read by **both** xUnit
(copied to the output folder) and Vitest. Both implementations must give identical results
(FR-AD-07: "same rounding as the server").

- Include every example from the requirements doc: 583 @ 15% → 87; 875 @ 10% → 88;
  18000 @ 15% → 2700/15300; 87 split 29/29/29.
- Plus edge cases: 0%, 100%, 33.33%, a single course, zero fees, uneven splits, ties.
- Invariants checked over randomised inputs: the parts add up to the total; each share is ≤ its
  course fee; payable is ≥ 0.

**Frontend:** `shared/lib/fees.ts`, the same algorithm in safe-integer maths, asserting bounds
(fee ≤ 10⁷ keeps `fee × 10⁴` < 2⁵³).

**Docs:** D: rounding rule, tie-break rule, why basis points, shared-vector parity strategy.

**Commits:** `feat(domain): fee calculator with largest-remainder split`, `test: shared fee vectors
for C# and TS`, `feat(web): client fee calculator`.

---

### P4 — Admission (FR-AD-01..09)

**Database:** `students` (with `paid_amount`, generated `due`, CHECK constraints), `student_courses`,
and `branch_registration_counters` (FR-AD-09, Could; cheap because it reuses the receipt-counter
pattern).

**API:** `POST /students` takes `{ name, mobile, programId, courseIds, discountPercent, branchId }`
and returns `201` with the student details plus an optional
`warnings: [{ code: "DUPLICATE_MOBILE_IN_PROGRAM", message }]` (FR-AD-08).

- **Check order**:
  1. Shape: 400. Covers a required name, BD mobile, at least one course, no duplicate course id,
     and a discount between 0 and 100 with at most 2 decimals.
  2. Existence: 404 for branch, program or course.
  3. Membership: 422 `COURSE_NOT_IN_PROGRAM`.
- Mobile is normalised (`+8801…`, `8801…` → `01XXXXXXXXX`).
- Fees are read and snapshotted into `student_courses` in one transaction; totals come from
  `FeeCalculator` (FR-AD-04, BR-03/05).
- The registration number is `{branchCode}{yy}{serial:00000}`, e.g. `0012600001`, where `yy` is the
  Dhaka year.

**Frontend:** the Admission (ভর্তি) screen.

- Program select, then course checkboxes showing current fees (FR-AD-02), plus a discount input.
- **Live preview** (FR-AD-07) using `fees.ts`.
- The submit button locks while saving.
- After saving: the course-wise breakdown with total fee, discount and payable (FR-AD-05), a link to
  Student details, and a warning banner for duplicates.
- Server field errors appear next to their fields (FR-AD-06).

**Tests**

- Admit, change a course fee, and confirm the student's snapshot and payable are unchanged
  (FR-PG-06, BR-03).
- Rounding through the API matches the vectors.
- Every validation branch returns its status and code.
- The duplicate-mobile warning appears without blocking.
- Mobile normalisation works.
- Registration serials are consecutive per branch and year.

**Docs:** D: admission branch = dropdown branch (used by the due report), mobile format and
normalisation, duplicate students allowed with a warning, registration-number format.

**Commits:** `feat(students): admission with fee snapshot`, `feat(students): registration numbers`,
`feat(web): admission screen with live preview`.

---

### P5 — Student list and details, read side (FR-SL-01..05, FR-SD-01..03)

**API**

- `GET /students?q=&branchId=&programId=&hasDue=&page=1&size=20&sort=name|-due|admittedAt` returns
  `{ items, page, size, totalItems, totalPages }`. Each item has name, mobile, program, payable,
  paid and due.
- `q` containing only digits searches mobile (partial); otherwise it is a case-insensitive partial
  name match using the trigram index. LIKE wildcards are escaped. `size` is at most 100.
- `GET /students/{id}` returns the full ledger:
  - course snapshot lines, discount, payable, paid and due
  - payments with status `Active`/`Reversed`
  - reversals with original receipt, amount, reason, time and reversing branch

**Frontend**

- Student তালিকা page: debounced search, filters, sort and paging, **all kept in URL search
  params** (shareable; FR-DR-05 links here later). A row click opens details (FR-SL-03).
- Student details page: summary cards, course table, payments table and reversals table. The
  payment and reversal actions arrive in P6 and P7.

**Tests:** partial and case-insensitive name search, partial mobile search, each filter, each sort,
paging bounds, and 404 for an unknown id.

**Docs:** D: paged envelope for "list all students", search semantics, URL-as-state.

**Commits:** `feat(students): searchable paged list`, `feat(students): ledger details`,
`feat(web): student list and details`.

---

### P6 — Payments and receipts (FR-PY-01..08, FR-RC-01..05, BR-07/08/10/12/14, NFR-01/02)

The core of the brief. This phase gets the most tests.

**Database:** `payments` (§4).

**`POST /students/{id}/payments`**: body `{ amount, receivedAt?, branchId }`, header
`Idempotency-Key`.

1. **Validate (400):**
   - `amount` is a whole number above 0.
   - `receivedAt` has an offset and is not later than server time.
   - The header is present.
   - **Backdating limit (BR-14):** the Dhaka date of `receivedAt` must be today or yesterday,
     otherwise 422 `RECEIVED_AT_TOO_OLD`.
2. **Redis fast path:** look up `idem:payment:{key}`. If it hits with the same fingerprint, return
   `200` with the stored body; with a different fingerprint, return 422.
3. **Transaction (READ COMMITTED):**
   1. `SELECT … FROM students WHERE id = @id FOR UPDATE` (404 if none).
   2. Re-check the key in `payments`, which is now visible because we hold the lock: replay or
      mismatch.
   3. Check the branch exists (404).
   4. `due = total_payable − paid_amount`. If `amount > due`, return 422 `AMOUNT_EXCEEDS_DUE`
      ("Amount X is more than the current due of Y.").
   5. `UPDATE branch_receipt_counters SET last_serial = last_serial + 1 WHERE branch_id = @b
      RETURNING last_serial`. A rollback returns the number, so no gap appears.
   6. Insert the payment (receipt = code + `D7` serial, `due_after`), set
      `students.paid_amount += amount`, and commit.
4. **After commit:** cache the response in Redis for 24 h, then return
   `201 { payment, receiptNo, due }`.
5. **Backstop:** a unique violation on `idempotency_key` (the same key racing on two students)
   re-reads the stored payment, then replays or returns a mismatch.

**Other endpoints:** `GET /payments/{id}` returns receipt data: student, registration number,
program, branch, amount, receipt, Dhaka time and due after (FR-RC-05).

**No PUT, PATCH or DELETE** routes for payments; a test asserts 405 (FR-PY-06).

**Frontend**

- "টাকা নাও" form on the details page:
  - Amount, plus an optional received time (`datetime-local`, read as Dhaka time).
  - Shows the current due and a **Pay full due** shortcut (FR-SD-07).
- Behaviour:
  - Button locks while the request runs; one idempotency key per payload (FR-UI-02).
  - On success, a toast "Receipt 0010000042 issued" and a refresh of the ledger queries without a
    page reload (FR-SD-06).
- Printable receipt at route `/receipts/:paymentId`: A5 print CSS and a print button.

**Tests**

- *Contract*
  - Receipt format; paying at another branch uses that branch's prefix (FR-PY-05).
  - 422 message text contains the due.
  - 400 for `1500.50`, `0` and negative amounts.
  - Future `receivedAt` gives 400 (fake clock); BR-14 edges: yesterday 00:00 Dhaka is allowed,
    the day before is rejected.
  - Replay returns 200 with an identical body and no second row; same key with a different amount
    gives 422.
  - Missing header gives 400; 405 on PUT/PATCH/DELETE.
- *Concurrency (NFR-01)*
  - 50 parallel payments on one student whose sum exceeds the due.
  - Expect: paid = payable exactly, successes + 422s = 50, and receipts are consecutive.
- *Gap-free (NFR-02)*
  - Interleave failing (over-due) and successful payments across 3 students on one branch, in
    parallel.
  - Expect: serials are exactly `1..N`, and the counter equals N.
- *Concurrent duplicates:* the same key sent 10× in parallel gives one row, one 201 and nine 200s.
- *Redis down:* a factory with an unreachable Redis is still correct (NFR-05).

**Docs:** D-entries for receipt counter vs SEQUENCE/INCR, lock order, idempotency semantics
(required header, fingerprint, 24 h cache vs permanent DB uniqueness, 200 on replay), BR-14
backdating, `branchId` in the body, denormalised `paid_amount` plus CHECK, `due_after`.

**Commits:** `feat(payments): locked payment transaction with gap-free receipts`,
`feat(payments): idempotency with Redis fast path`, `test(payments): concurrency and gap-free
receipts`, `feat(web): take payment and print receipt`.

---

### P7 — Reversals (FR-RV-01..05, FR-SD-05, BR-11)

**Database:** `reversals` (§4).

**`POST /payments/{id}/reversal`**: body `{ reason, branchId }`, header `Idempotency-Key`.

1. **Validate:** reason is at least 5 characters after trimming and at most 500; the header is
   present.
2. **Transaction:**
   1. Load the payment (404), then lock its student `FOR UPDATE`.
   2. **Idempotency check first:** a replay of a successful reversal must return 200, not 409.
   3. An existing reversal returns 409 `PAYMENT_ALREADY_REVERSED`.
   4. Insert the reversal (`payment_branch_id` = original branch; `reversing_branch_id` from the
      body), set `paid_amount −= amount`, and commit.
3. **Backstop:** a unique violation on `reversals.payment_id` returns 409.

**Frontend**

- A "Reverse" button on each active payment opens an **in-page dialog**. The dialog shows the
  receipt and amount and asks for a reason (≥ 5 chars, validated live) (FR-RV-05).
- Submit locks; toast; ledger refresh.

**Tests**

- Reverse, and the due rises by the amount (FR-RV-04).
- A second reverse returns 409; 10 concurrent reversals give exactly one 201.
- A replay with the same key returns 200.
- The payment row is byte-identical before and after (FR-RV-03).
- The next payment gets the next serial; a reversed number is never reused (FR-RC-04).

**Docs:** D: reversal branch stored for audit but counted under the original branch; ordering of
the idempotency check vs 409.

**Commits:** `feat(reversals): reverse payment once with reason`, `feat(web): reverse dialog`.

---

### P8 — Daily collection report (FR-CL-01..07, BR-09/13)

**API:** `GET /branches/{id}/collections?date=YYYY-MM-DD[&format=csv]`

- Payments: `branch_id = b AND received_at ∈ DayRangeUtc(date)`.
- Reversals: `payment_branch_id = b AND reversed_at ∈ DayRangeUtc(date)`.
- Summary: `paymentCount`, `grossCollected`, `reversalCount`, `totalReversed`, `netCash`, computed
  in SQL.
- **The report shows only facts that happened on that day.** Payment rows carry **no current
  status column**, so a later reversal cannot change an older day's report (FR-CL-05).
- CSV: UTF-8 **with BOM** (Excel plus Bangla text), `Content-Disposition:
  collection-001-2026-12-10.csv` (FR-CL-07).
- Bad date gives 400 `INVALID_DATE`; unknown branch gives 404.

**Frontend:** the দৈনিক collection screen.

- Branch comes from the dropdown; date defaults to Dhaka today (FR-CL-06).
- Summary cards, payments table, reversals table.
- Print view (print CSS) and a CSV download link.

**Tests**

- Payments at 23:59:59 and 00:00:00 Dhaka land on the correct days.
- A reversal made today of yesterday's payment, at **another** branch:
  - It appears in today's report of the **original** branch.
  - Yesterday's report is unchanged (JSON snapshot taken before and after).
- CSV content and headers.
- Day boundaries do not depend on the host time zone (unit tests, plus the API container running
  in New York time).

**Docs:** D: report semantics, why there is no status column, CSV BOM, `date` defaulting.

**Commits:** `feat(reports): daily collection by branch and Dhaka date`, `feat(reports): CSV
export`, `feat(web): daily collection screen with print`.

---

## 6. Phases — hardening and bonuses

### P9 — Delivery hardening and demo seed (FR-CF-04/05, FR-UI-01..06, NFR-05/08/09)

**Seed data (FR-CF-05)** runs when `Database__SeedDemoData=true` and the DB is empty. It goes
**through the real handlers**, so every rule applies.

- Branches: 001 Farmgate, 002 Mirpur, 003 Chattogram GEC.
- *HSC 2027 Academic*: Physics 6000, Chemistry 6000, Biology 5500, Higher Math 5500.
- *Medical Admission 2027*: Biology 9000, Chemistry 8000, Physics 8000, Model Test 3000.
- About 20 students with mixed discounts, payments across branches, and two reversals.

**UI audit, a checklist against FR-UI-01..06:**

- Double-click every submit button.
- Stop the API and click around: every screen must show a readable error.
- Set the browser time zone to America/New_York and confirm all times still show Dhaka.
- Check money grouping and toasts.
- Confirm no blank page anywhere.

**Other hardening**

- Integration test with Redis unreachable (if not already done in P6).
- Request body size limit.
- nginx security headers.
- Health check documented.
- Optional: rate limiting on write endpoints (NFR-05 "optional"); otherwise it goes in DECISIONS
  "production".
- README complete: setup, env vars, run, tests, API list, screenshots optional.
- *(Could)* Playwright smoke test: admit → pay → reverse → collection report.

**Commits:** `feat(seed): demo data through domain handlers`, `fix(web): UI audit findings`,
`docs: README run/test/config`.

### P10 — Bonus: branch due report (FR-DR-01..05)

- `GET /branches/{id}/due-report?asOf=YYYY-MM-DD` returns
  `{ branch, asOf, programs: [{ programId, name, students, payable, paid, due, studentsWithDue }], totals }`.
- **Without `asOf`:** group the branch's admitted students by program, using `paid_amount`. Due
  counts payments taken at **any** branch (FR-DR-03).
- **With `asOf`:** `end = DayRangeUtc(asOf).End`.
  - Include students with `admitted_at < end`.
  - Paid = payments with `received_at < end` − reversals with `reversed_at < end`.
- **Frontend:** a due-report tab with an as-of picker. A row click opens
  `/students?branchId=&programId=&hasDue=true` (FR-DR-05).
- **Tests:** payments at other branches count toward the admission branch; `asOf` excludes later
  payments, admissions and reversals; totals add up.
- **Docs:** D: as-of uses `received_at` (so a backdated payment counts on its business date).

### P11 — Bonus: load test (FR-LT-01..05, NFR-01..04, NFR-06)

**Layout**

```
loadtest/
  docker-compose.loadtest.yml   api × 2 replicas + nginx LB on :8080 (NFR-03)
  nginx-lb.conf
  k6/payments.js                scenarios below (runs in grafana/k6 container on the compose network)
  checks.sql                    post-run integrity checks
  run.sh                        one command: up → seed → k6 → checks → results/<timestamp>.md
  results/
```

**k6 scenarios, all running at the same time:**

1. **Throughput:** constant arrival rate of 10 req/s (600 payments/min) for 3 minutes across
   3 branches and 300 students. Threshold: p95 < 300 ms (NFR-04).
2. **Hot student:** 50 VUs paying one student until the due is exhausted (NFR-01).
3. **Failure mix (~20%):** over-due amounts, `1500.5`, future `receivedAt`, unknown student
   (FR-LT-02).
4. **Duplicates:** the same `Idempotency-Key` sent 5× concurrently (FR-LT-03).
5. **Concurrent reversals:** 10× on the same payment (FR-LT-03).

**`checks.sql` (FR-LT-04)** verifies, per branch:

- `count(*) = max(serial) = counter.last_serial`, with no duplicate serials.
- Every `receipt_no = lpad(code,3) || lpad(serial,7)`.
- For every student, `paid_amount` equals the amount recomputed from the ledger and is ≤
  `total_payable`.
- At most one reversal per payment.

**Search performance (NFR-06):** seed 100k students with `generate_series`, then run
`EXPLAIN ANALYZE` on the search query. The target is under 200 ms and the trigram index must be
used.

**README (FR-LT-05):** machine specs, instance count, throughput, p50/p95/p99, error breakdown by
status/code, and the check output.

**Docs:** D: load-balancer setup, methodology, and what was not measured.

### P12 — Stretch EX features (time-boxed, in this order)

Every item is an **additive migration**. Never alter Must behaviour, exact paths, or immutability.
Stop at the 4:00 PM cut line.

| Order | Item | Why this order |
| --- | --- | --- |
| 1 | EX-10 Audit log (EF `SaveChanges` interceptor + explicit money-write entries, `GET /audit-log`) | Strongest production signal for a money system |
| 2 | EX-03 Payment method + transaction id, collection split by method | Small migration; high value for reconciliation |
| 3 | EX-02 Cashier name from a branch cashier list | Answers "who took the money" |
| 4 | EX-12 CSV export of student list and due report | Reuses the P8 CSV writer |
| 5 | EX-05 QR code on the printable receipt | Frontend only |
| 6 | EX-06 Day close | Largest; only if everything above is done |

Unbuilt items go to DECISIONS "What I would add in production", with a one-line design each.

### P13 — Final verification and submission

- [x] Fresh `git clone` into a temp folder, `docker compose up --build` on empty volumes, then the
      full walkthrough:
  1. Create a branch.
  2. Create a program.
  3. Admit a student.
  4. Pay, including a double-click and an over-due amount.
  5. Reverse.
  6. Check the collection reports for today and yesterday.
  7. Check the due report.

  Done 12 Dec on a copy of the uncommitted working tree (not a clone), all 15 checks passing;
  results in [TRACEABILITY.md](./TRACEABILITY.md).
- [ ] All tests, CI green, and the load test re-run if money code changed after P11.
      Tests and load test done 12 Dec (348 backend, 171 frontend; load run `20261211T213236Z`,
      0 violations). CI is checked after the push.
- [x] Walk the **traceability matrix** in the requirements doc: every brief row has evidence (a test
      name or a screen).
- [x] DECISIONS: all 13 open decisions from the requirements doc are recorded (§9.1 map), plus
      "What changes in production".
- [x] AI_USAGE: final pass, kept short.
- [x] No secrets, no `*.pdf` brief, no TODOs or dead code; the `.env.example` files are complete.
- [ ] Push, check the public repo shows `backend/` and `frontend/`, tag `v1.0.0`, and **you submit
      the form** before 11:59:59 PM on 12 Dec.

---

## 7. Test strategy summary

| Layer | Tool | What it proves |
| --- | --- | --- |
| Domain unit | xUnit | Rounding, split, Dhaka days, receipt formatting, mobile normalisation, value objects |
| Shared vectors | xUnit + Vitest on one JSON file | Client preview = server maths (FR-AD-07) |
| Validators | xUnit | Every 400 rule, field keys in camelCase |
| API integration | xUnit + WebApplicationFactory + Testcontainers (Postgres 17, Redis 7) + Respawn + TestClock | Contract, status codes, error codes, DB constraints, time edges |
| Concurrency | Same, with `Task.WhenAll` bursts | NFR-01/02, double reversal, duplicate keys |
| Frontend unit/component | Vitest + Testing Library + MSW | Forms, double-submit lock, error rendering, Dhaka formatting |
| E2E (Could) | Playwright | One happy path across screens |
| Load | k6 + `checks.sql` on 2 instances | NFR-01..04 under real load |

---

## 8. Risks and mitigations

| Risk | Mitigation |
| --- | --- |
| Time: 3 days for Musts + bonuses | Strict priority order, cut lines (§2), push every phase |
| Docker bridge on the dev machine has no internet, so `compose --build` hangs | Fix Docker networking in P0; until then, `docker build --network host`. Reviewers are unaffected |
| Concurrency bugs only show under load | Concurrency tests in P6/P7 run in CI; DB CHECK on `paid_amount` as a last line of defence |
| Client and server rounding drift | One shared vector file tested on both sides (P3) |
| Cashier PC time zone leaks into `receivedAt` | String-based Dhaka conversion plus a test with a non-Dhaka TZ |
| Very new toolchain (TS 7, Vite 8, .NET 10) | Lockfiles committed, versions pinned centrally, CI on every push |
| Brief graders call the API without `Idempotency-Key` | Clear 400 message naming the header; documented in README and DECISIONS |

---

## 9. Documentation protocol — DECISIONS.md and AI_USAGE.md

Both files are updated **in the same commit series as the code they describe**, at the end of every
phase. They are never left for the last night.

### 9.1 DECISIONS.md

**Target structure**

1. Context and assumptions
2. Architecture
3. Data model and money
4. Receipts, locking and concurrency
5. Idempotency
6. Time and reporting
7. API contract choices
8. Caching (Redis)
9. Frontend
10. Testing and load-test methodology
11. Trade-offs accepted
12. What changes in production

**Entry template** (numbered sequentially, never renumbered):

```markdown
### D-14 Receipt serial allocation (FR-RC-02, FR-RC-03, BR-12)
**Decision:** Per-branch counter row incremented with UPDATE … RETURNING inside the payment transaction.
**Why:** A rollback releases the number, so failed payments leave no gap; the row lock serialises branches across instances.
**Rejected:** Postgres SEQUENCE and Redis INCR — both burn numbers on rollback.
**Evidence:** `PaymentConcurrencyTests.Receipts_stay_gap_free_with_mixed_failures`, `loadtest/checks.sql`.
```

**Where each open decision from the requirements doc gets recorded**

| Requirements-doc decision | Recorded in phase |
| --- | --- |
| Receipt format | P1 |
| Receipt counter | P6 |
| Backdated receivedAt | P6 |
| Course-wise discount | P3 |
| Admission branch | P4 |
| Payment branch input | P6 |
| Reversal branch | P7 |
| Locking | P6 |
| Redis contents | P1 + P6 |
| Mobile format | P4 |
| Duplicate students | P4 |
| Report day | P8 |
| Production changes | P12 (unbuilt EX items) + P13 |

### 9.2 AI_USAGE.md

**Target structure** (kept to about one page, as the brief asks for "short"):

1. **Tools:** Claude Code (Claude Opus 5.5) in the Claude desktop app.
2. **How I worked:** I wrote the requirements doc, then prompted phase by phase. I reviewed every
   diff, ran the tests myself, and committed manually.
3. **Table, one row per phase:**

   | Area | What the AI did | My prompt / direction | Where it was wrong | How it was caught |
   | --- | --- | --- | --- | --- |

4. **Prompt log:** one line per prompt, giving the date, the gist of the prompt, and the outcome.

**Rules**

- Log **every** AI mistake that was found, whether by warnings-as-errors, a failing test, code
  review, runtime checks, or you. Include how it was caught.
- I draft each entry at the end of a phase. **You review and edit it**, because the file is your
  statement.
- Where you caught something yourself, say so in your words.

### 9.3 Back-fill for P0 (already known)

**Prompt log**

1. 10 Dec: "Follow the md file … set up the project with a production-grade architecture." The
   result was the scaffold (commit `0357ac7`).
2. 10 Dec: "Generate a detailed plan … including how AI_USAGE and DECISIONS get updated." The
   result is this document.

**Scaffold mistakes to record**

| Where it was wrong | How it was caught |
| --- | --- |
| First picked EF Core 11 / Npgsql 11 packages (which target .NET 11) for a .NET 10 SDK | Checked package target frameworks before restoring; pinned to 10.x |
| Mixed EF Core patch versions (10.0.15 vs 10.0.16) | MSB3277 build warnings; fixed with central transitive pinning |
| Wrote a Dockerfile `HEALTHCHECK` that would have started a second copy of the API | Self-review before running; removed |
| Blamed the `dotnet restore` hang in Docker on IPv6 | A `curl` test from a container showed no outbound network on this machine's Docker bridge at all; the change was reverted |
| Used an obsolete Testcontainers constructor and a class name that breaks CA1711 | Warnings-as-errors build |
| Left `eslint-disable` comments in an oxlint project (they do nothing) | Lint output still showed the warnings; replaced with oxlint directives |
| Npgsql Kerberos (`libgssapi_krb5`) error noise in container logs | Read the container logs during the compose smoke test; disabled GSS in the connection strings |
