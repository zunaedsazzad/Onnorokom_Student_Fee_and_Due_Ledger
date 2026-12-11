# Decisions

Assumptions, trade-offs, and what would change in production. Entries are numbered in the order
they were made and are never renumbered. Each entry names the requirement IDs it serves (see the
[functional requirements](./Udvash%20Unmesh%20Fee%20%26%20Due%20Ledger%20%E2%80%94%20Functional%20Requirements.md))
and where the evidence lives.

Every entry uses the same fields: **Decision** (what was chosen), **Why**, **Rejected** (the
alternatives considered), and **Evidence** (the code or test that proves it).

**The 13 open decisions from the requirements doc, and where each is answered**

| Open decision | Entry |
| --- | --- |
| Receipt format | D-23 |
| Receipt counter | D-39 |
| Backdated receivedAt | D-43 |
| Course-wise discount | D-30 |
| Admission branch | D-33 |
| Payment branch input | D-44 |
| Reversal branch | D-46 |
| Locking | D-40 (and D-04) |
| Redis contents | D-26, D-16 |
| Mobile format | D-09 |
| Duplicate students | D-34 |
| Report day | D-12, D-49 |
| Production changes | §12 |

Evidence for every brief requirement, row by row: [docs/TRACEABILITY.md](./docs/TRACEABILITY.md).

---

## 1. Context and assumptions

### D-01 Scope and order of work
- **Decision:** Build every **Must** first, then the **Should** items inside those modules, then the
  brief's two bonuses (due report, load test). The extra (EX) features come last and are
  time-boxed. There is no login (as the brief says); the branch is picked from a dropdown at the top
  of every page.
- **Why:** The repository is judged as it stands at the deadline. A working core beats a wide but
  shaky feature list.
- **Evidence:** [docs/IMPLEMENTATION_PLAN.md](./docs/IMPLEMENTATION_PLAN.md) §1–§2.

## 2. Architecture

### D-02 Four backend layers
- **Decision:** `Domain` → `Application` → `Infrastructure` → `Api`, with dependencies pointing
  inward only. Money, fee and Dhaka-time rules live in `Domain` with no package dependencies.
- **Why:** The rules that move money can be unit-tested without a database or web host.
  Persistence and Redis are replaceable adapters.
- **Rejected:** A single project. It is faster to start, but the money rules end up mixed with EF and
  HTTP code.

### D-03 Use-case handlers without a mediator library
- **Decision:** One handler class per use case. Handlers are marked with `IHandler`, registered as
  scoped by an assembly scan, and injected straight into endpoints.
- **Why:** Plain classes are explicit, easy to step through, and easy to test.
- **Rejected:** MediatR. Its licence is now commercial, and a pipeline adds indirection this app
  does not need.
- **Evidence:** `Application/DependencyInjection.cs`.

### D-04 Application layer reads and writes through `IAppDbContext`; locking SQL stays in Infrastructure
- **Decision:** `Application` references EF Core and works through `IAppDbContext` (DbSets added
  per feature). Row locks (`SELECT … FOR UPDATE`) and the receipt-counter `UPDATE … RETURNING` will
  sit behind dedicated ports implemented in Infrastructure.
- **Why:** LINQ queries in handlers stay simple. The concurrency-critical SQL lives in one
  reviewable file.
- **Rejected:** A repository per entity, which wraps EF for little gain.

### D-05 Endpoint modules registered through DI
- **Decision:** Each feature exposes an `IEndpointModule`. Modules are found by assembly scan,
  registered in DI, and mapped at startup.
- **Why:** Adding a feature never edits `Program.cs`. Tests can register extra *probe* modules to
  exercise the shared pipeline.
- **Evidence:** `Api/Endpoints/IEndpointModule.cs`, `IntegrationTests/Support/ProbeEndpoints.cs`.

### D-06 Toolchain and build hygiene
- **Decision:**
  - .NET 10 (current LTS; meets ".NET 8+").
  - Analyzers at `latest-recommended`, with warnings treated as errors.
  - Central package versions with **transitive pinning**.
  - `dotnet-ef` pinned as a local tool.
- **Why:** Mixed EF Core patch versions were already caught once (MSB3277), and pinning stops that
  happening again. A clean build is a cheap quality bar.

## 3. Data model and money

### D-07 Money is whole taka: `bigint` in the database, `decimal` in request DTOs (BR-01)
- **Decision:** All money columns are `bigint` taka. Request DTOs carry money as `decimal`, and the
  `WholeTaka()` rule rejects fractions.
- **Why:** With `long` in the DTO, `1500.50` fails JSON binding with a generic error. With `decimal`
  plus a validator, the cashier sees "Amount must be a whole number of taka." next to the field.
- **Evidence:** `Application/Common/Validation/RuleBuilderExtensions.cs`,
  `ErrorPipelineTests.Validation_errors_are_reported_per_field_in_camel_case`.

### D-08 Schema conventions
- **Decision:** snake_case names (`EFCore.NamingConventions`); migrations applied on startup; the
  first migration enables `pg_trgm` for partial name and mobile search (NFR-06).
- **Why:** Hand-written SQL (row locks, load-test checks) stays readable. One-command start
  (FR-CF-04).
- **Evidence:** `Persistence/Migrations/*_Init.cs`, `DatabaseTests.Startup_migrations_install_pg_trgm`.

### D-09 Bangladeshi mobile format (requirements-doc decision "Mobile format")
- **Decision:**
  - Accept `01[3-9]` + 8 digits.
  - Also accept the `+880` / `880` forms, spaces and dashes.
  - Store the normalised `01XXXXXXXXX`.
- **Why:** Front-desk staff type numbers in many forms; search and duplicate checks need one
  canonical form.
- **Evidence:** `Domain/Students/MobileNumber.cs`, `MobileNumberTests`.

### D-24 Branch names are unique ignoring case and extra spaces (FR-BR-02)
- **Decision:** The name is trimmed and inner whitespace collapsed before saving, so `" Mirpur  DOHS"`
  is stored as `"Mirpur DOHS"`. A unique index on `lower(name)` makes `MIRPUR` a duplicate of
  `Mirpur`. It is an expression index created with raw SQL in the migration, because EF Core
  cannot model one. Names are 1–100 characters.
- **Why:** Two branches that differ only in case or spacing would be indistinguishable in the
  dropdown and on receipts.
- **Evidence:** `Domain/Branches/Branch.cs`, `*_AddBranches.cs`,
  `BranchTests.Duplicate_name_ignoring_case_and_spaces_is_409_on_the_name_field`.

### D-27 Program and course rules (FR-PG-01/02)
- **Decision:**
  - A program and all its courses are saved in **one insert**: all or nothing.
  - A program has 1–50 courses. Courses keep the order they were entered (`position`).
  - Program names are unique ignoring case and spacing, like branch names (D-24).
  - Course names are unique **within their program only**, ignoring case and spacing. "Physics"
    can exist in both HSC and SSC. A duplicate inside one request is a 400 on the **second**
    occurrence (`courses[1].name`), so the form marks the row to fix. A unique index on
    `(program_id, lower(name))` is the backstop.
  - A fee is whole taka from 0 to 10,000,000 (1 crore). 0 is allowed for a free course.
- **Why:** Two courses called "Physics" in one program would be indistinguishable on admission
  and in fee breakdowns; across programs they are normal. The upper bound catches a typo with an
  extra zero long before it becomes a student's due.
- **Evidence:** `Domain/Programs/AcademicProgram.cs`, `CreateProgramRequestValidator`,
  `ProgramTests.One_invalid_course_creates_nothing`,
  `ProgramTests.Duplicate_course_names_in_one_request_are_400_on_the_second_one`.

### D-28 Fee changes: current fee plus append-only history (FR-PG-04..06)
- **Decision:**
  - `PATCH /courses/{id}` with `{ fee }` changes the course's **current** fee and writes a
    `course_fee_changes` row (old fee, new fee, time) in the same transaction.
  - Saving the same fee is a no-op: 200 with the course, no history row, no cache flush. A
    `CHECK (old_fee <> new_fee)` keeps that true in the database.
  - History is append-only and returned newest first by `GET /courses/{id}/fee-history`.
  - The current fee is only read at admission time, where it is copied onto the student (P4).
    So a change can never alter an admitted student's fee, discount, payable or due (FR-PG-06,
    BR-03).
- **Why:** A history full of "5000 → 5000" rows would hide the real changes.
- **Evidence:** `Course.ChangeFee`, `ProgramTests.Same_fee_is_a_no_op_without_history`,
  `ProgramTests.History_is_newest_first`.

### D-30 Discount rounding and course-wise split (BR-04..BR-06; requirements-doc decision "Course-wise discount")
- **Decision:**
  - **Total discount** = total fee × percent ÷ 100, rounded to whole taka, exact .5 going up
    (`decimal` maths with `MidpointRounding.AwayFromZero`). 583 at 15% = 87.45 → 87; 875 at 10%
    = 87.5 → 88.
  - **Payable** = total fee − total discount.
  - **Per course**, the total discount is split in proportion to each fee: everyone first gets
    `floor(discount × fee ÷ total fee)`, then the few leftover taka go one each to the largest
    remainders. Equal remainders go to the **larger fee**, then to the **earlier course**. 87 over
    194/194/195 gives 29/29/29.
  - Only the total is defined by the brief; the split exists so the screens can show a per-course
    discount whose parts always add up to the total.
- **Why:** Rounding each course separately can make the parts disagree with the total by a taka or
  two, and the receipt would not add up. Largest remainder is the standard fix. The tie-break must
  be fixed so the server and the preview pick the same course. A share can never exceed its course
  fee, because the discount never exceeds the total fee.
- **Edge cases:** all fees 0 → everything 0; 100% → payable 0; a free course gets no share.
- **Why basis points in the client:** percent × 100 is an integer (33.33 → 3333). The browser then
  works only on integers below 2⁵³ (fee ≤ 10⁷, at most 50 courses), so floating point never
  enters the money maths. The server checks, over random inputs, that this integer form equals
  BR-04's decimal form.
- **Evidence:** `Domain/Fees/FeeCalculator.cs`, `frontend/src/shared/lib/fees.ts`,
  `FeeCalculatorTests.Invariants_hold_for_random_inputs` (5,000 random cases: parts add up, each
  share ≤ its fee, payable ≥ 0).

### D-31 One set of golden vectors for server and browser (FR-AD-07)
- **Decision:** `contracts/fee-calculation.vectors.json` holds 16 cases: every example from the
  brief plus edge cases (0%, 100%, 33.33%, half a taka, zero fees, both tie-breaks, the largest
  allowed program). xUnit (`FeeCalculatorTests`) and Vitest (`fees.test.ts`) both load the file
  and must match it exactly.
  - The expected values were produced by a **third, independent** implementation (a short Python
    script using decimal maths straight from the rule text), not by either app's code. The brief's
    examples were checked by hand.
  - The percent is a string in the file, so 33.33 is exact.
- **Why:** The admission preview must show what the server will save, to the taka. Two
  implementations of one rule drift unless one test set binds them.
- **Build note:** Frontend tests are type-checked by `tsconfig.test.json`. The production build
  uses only the app config, because the Docker build context (`frontend/`) does not contain
  `contracts/`.
- **Evidence:** `contracts/fee-calculation.vectors.json`, both test files.

### D-32 Admission copies fees; checks run in a fixed order (FR-AD-01..07)
- **Decision:**
  - `POST /students` reads the chosen courses' **current** fees and copies name, fee, discount
    share and payable into `student_courses` in the same transaction that creates the student.
    Totals come from `FeeCalculator` (D-30). Nothing later reads `courses.fee` for this student.
  - Course lines are stored **in the program's course order**, whatever order the boxes were
    ticked in. The BR-06 tie-break ("earlier course") therefore means the same thing on the server
    and in the preview.
  - Check order: shape → 400 `VALIDATION_FAILED` (name, BD mobile, at least one course, no repeated
    course, discount 0–100 with ≤ 2 decimals); existence → 404 `BRANCH_NOT_FOUND`,
    `PROGRAM_NOT_FOUND`, `COURSE_NOT_FOUND`; membership → 422 `COURSE_NOT_IN_PROGRAM`, with the
    offending `courseIds[i]` in `errors` so the form marks the course list.
  - `students.due` is a stored generated column (`total_payable - paid_amount`) and
    `CHECK (paid_amount BETWEEN 0 AND total_payable)` guards the balance for P6/P7.
- **Why:** The snapshot is what makes FR-PG-06 true by construction. A fixed check order gives the
  most useful error first: a typo in the form beats a missing record, which beats a mismatch.
- **Evidence:** `Domain/Students/Student.cs`, `AdmitStudent.cs`,
  `AdmissionTests.A_later_fee_change_does_not_change_an_admitted_student`,
  `AdmissionTests.Admission_through_the_api_matches_the_shared_fee_vectors` (all 16 vectors).

### D-33 The admission branch is the branch in the top dropdown (requirements-doc decision "Admission branch")
- **Decision:** The admission form sends the selected branch as `branchId`; it is stored as
  `students.admission_branch_id` and shown on the result. There is no separate branch field on the
  form. The due report (P9) filters students by this branch.
- **Why:** The operator is at one branch; asking again invites a wrong pick. The same rule is used
  for payments (P6), so "my branch" means one thing everywhere.

### D-34 Duplicate students are allowed, with a warning (requirements-doc decision "Duplicate students", FR-AD-08)
- **Decision:** If the same normalised mobile already exists **in the same program**, the
  admission still succeeds (201) and the response carries
  `warnings: [{ code: "DUPLICATE_MOBILE_IN_PROGRAM", message }]` naming up to three earlier
  students with their registration numbers. The screen shows it as a banner above the result.
  The same mobile in another program gives no warning.
- **Why:** Siblings often share a guardian's phone, so blocking would stop real admissions. A
  warning catches the common mistake (saving the same student twice) without that cost. The
  lookup uses the `(program_id, mobile)` index.
- **Evidence:** `AdmissionTests.A_mobile_already_in_the_program_is_a_warning_not_an_error`.

## 4. Receipts, locking and concurrency

### D-10 Explicit transactions; no automatic retries
- **Decision:** `ITransactionRunner` runs work in one READ COMMITTED transaction. Nested calls join
  the outer one. On failure the EF change tracker is cleared. `EnableRetryOnFailure` is **off**.
- **Why:** Money writes rely on row locks inside one transaction. A blind retry strategy would need
  an execution-strategy wrapper around every unit of work and could hide real conflicts. Clearing
  the tracker lets a handler re-read safely after a unique-key race (for idempotent replay).
- **Evidence:** `Infrastructure/Persistence/EfTransactionRunner.cs`.

### D-11 Database constraints are the race-safe backstop
- **Decision:** `IExceptionTranslator` maps PostgreSQL errors to API errors:
  - unique violation → 409 (by constraint name, or a generic `CONFLICT`)
  - check violation → 422
  - foreign-key violation → 422 `REFERENCE_NOT_FOUND`
  - deadlock or serialization failure → 409 `CONCURRENT_UPDATE`
- **Why:** Handlers pre-check to give friendly messages, but two cashiers can race past a
  pre-check. The constraint then decides, and the client still gets a clean 4xx instead of a 500.
- **Evidence:** `PostgresExceptionTranslator.cs`, `ErrorPipelineTests.Database_unique_violation_becomes_409`.

### D-23 Receipt format and branch code range (requirements-doc decision "Receipt format")
- **Decision:**
  - A receipt number is the 3-digit branch code followed by a 7-digit serial: `0010000042`.
  - Branch codes are `001`–`999`. In the API the code is a **3-character string**, so leading
    zeros survive; in the database it is a `smallint` with `CHECK (code BETWEEN 1 AND 999)`.
  - Each branch gets a `branch_receipt_counters` row (`last_serial = 0`) **in the same insert** as
    the branch, so the first payment never has to create it under contention.
  - `last_serial` has `CHECK (last_serial BETWEEN 0 AND 9999999)`.
- **Why:** Fixed width keeps receipts sortable and easy to read out over the phone. The limit is
  999 branches × 9,999,999 receipts per branch, far beyond this business. `000` is rejected so a
  receipt never starts with three zeros.
- **Rejected:** A numeric `code` in JSON. `1` and `001` would both be accepted and the zeros lost.
- **Evidence:** `Domain/Branches/BranchCode.cs`, `BranchReceiptCounter.cs`,
  `BranchTests.Invalid_code_is_a_field_error`, `BranchTests.Receipt_counter_row_is_created_with_the_branch`.

### D-29 Simultaneous fee changes: optimistic concurrency
- **Decision:** Each course row carries PostgreSQL's `xmin` as a row version. If two admins save a
  fee at the same moment, the second save finds the row changed and gets 409
  `CONCURRENT_UPDATE` ("Refresh and try again").
- **Why:** Without it, both saves could record history from the same old fee (5000 → 5500 and
  5000 → 6000), and the history would no longer add up. Fee changes are rare admin actions, so a
  retry message is fine there. Money paths (payments, reversals) will use row locks instead (P6),
  because a cashier must not be told to retry.
- **Evidence:** `CourseConfiguration` (`IsRowVersion`), `PostgresExceptionTranslator`,
  `ProgramTests.Simultaneous_fee_changes_never_record_a_stale_old_fee`.

### D-35 Registration numbers: branch, Dhaka year, gap-free serial (FR-AD-09)
- **Decision:**
  - Format `{branchCode:000}{yy}{serial:00000}`, e.g. `0012600001`: ten digits, like a receipt.
    `yy` is the **Dhaka** year of admission, so 31 Dec 18:00 UTC already counts as the new year.
  - Serials restart at 1 per branch each year, in `branch_registration_counters (branch_id, year)`.
    One `INSERT … ON CONFLICT DO UPDATE SET last_serial = last_serial + 1 RETURNING` inside the
    admission transaction creates or bumps the row. Simultaneous admissions at one branch queue on
    that row; a failed admission rolls the increment back, so there are no gaps.
  - `CHECK (last_serial BETWEEN 1 AND 99999)`: the 100,000th admission in a year at one branch
    gets 422 `REGISTRATION_SERIES_EXHAUSTED`.
- **Why:** A number staff can read aloud and that tells them the branch and year. A DB sequence
  would leave gaps on rollback and cannot restart per branch per year.
- **Evidence:** `RegistrationSerialAllocator.cs`,
  `AdmissionTests.Simultaneous_admissions_get_distinct_gap_free_serials`,
  `AdmissionTests.A_failed_admission_does_not_use_up_a_serial`,
  `AdmissionTests.Registration_serials_are_consecutive_per_branch_and_restart_each_dhaka_year`.

### D-39 Receipt serials come from a locked counter row (FR-RC-02/03, BR-12; requirements-doc decision "Receipt counter")
- **Decision:** Each branch has one `branch_receipt_counters` row. A payment takes its serial with
  `UPDATE branch_receipt_counters SET last_serial = last_serial + 1 WHERE branch_id = @b RETURNING
  last_serial`, **inside the payment transaction**, after every check that can refuse the payment.
  The receipt is `{branchCode:000}{serial:0000000}`. `payments` has two unique indexes, on
  `receipt_no` and on `(branch_id, serial)`, and the counter has `CHECK (last_serial <= 9999999)`;
  the 10,000,000th payment at one branch gets 422 `RECEIPT_SERIES_EXHAUSTED`.
- **Why:** A refused or failed payment rolls back and returns its number, so serials stay
  consecutive. The row lock serialises one branch's payments across API instances. Taking the
  serial last keeps that lock as short as possible.
- **Rejected:** A PostgreSQL `SEQUENCE` and Redis `INCR`: both hand out numbers outside the
  transaction, so a rollback leaves a gap.
- **Evidence:** `Infrastructure/Persistence/LedgerLocks.cs`,
  `PaymentConcurrencyTests.Receipts_stay_gap_free_when_failing_and_successful_payments_interleave`,
  `PaymentTests.An_amount_above_the_due_returns_422_stating_the_due_and_uses_no_receipt_number`,
  `PaymentTests.A_full_receipt_series_returns_422_and_takes_no_money`.

### D-40 Lock order: the student row first, then the branch counter (NFR-01, BR-08; requirements-doc decision "Locking")
- **Decision:** A payment runs in one READ COMMITTED transaction:
  1. `SELECT … FROM students WHERE id = @id FOR UPDATE` (404 if none).
  2. Look the idempotency key up in `payments` (replay or refuse).
  3. Check the received time (BR-10, BR-14), the branch (404) and `amount ≤ due` (422).
  4. Take the receipt serial (D-39), insert the payment, add the amount to `paid_amount`, commit.

  Reversals (P7) take the same two locks in the same order. All locking SQL sits in
  `LedgerLocks.cs`, behind `ILedgerLocks`.
- **Why:** Two cashiers paying for one student queue on the student row, so the second one sees
  the first one's payment and gets a correct 422. A fixed order means no two transactions can wait
  on each other in a cycle, so there are no deadlocks.
- **Rejected:** Optimistic concurrency (D-29) for money: under contention most cashiers would get
  "try again". SERIALIZABLE isolation: the same retries, with nothing gained over one row lock.
- **Evidence:** `PaymentConcurrencyTests.Fifty_simultaneous_payments_never_collect_more_than_the_payable`
  (50 requests at once against a 15,300 due: exactly 34 × 450 succeed, 16 get 422, receipts 1–34).

### D-41 `paid_amount` is stored on the student, and each payment keeps `due_after` (BR-07)
- **Decision:** `students.paid_amount` changes in the same locked transaction as each payment (and
  reversal, P7). `CHECK (paid_amount BETWEEN 0 AND total_payable)` stays as the last line of
  defence, and `due` is a generated column. Each payment also stores `due_after`, the due right after
  it.
- **Why:** Reading the due is one indexed row, not a sum over payments, which the student list and
  the due report need. `due_after` lets a replay return exactly the original response and lets a
  receipt print "Due after this payment" without recomputing history.
- **Evidence:** `StudentConfiguration.PaidAmountRangeCheck`, `Domain/Ledger/Payment.cs`,
  `PaymentTests.Resending_a_key_returns_the_original_response_with_200_and_no_second_payment`.

### D-46 A reversal is its own row, counted under the original payment's branch (FR-RV-01..04, BR-11; requirements-doc decision "Reversal branch")
- **Decision:**
  - `POST /payments/{id}/reversal` with `{ reason, branchId }` inserts one `reversals` row and
    lowers the student's `paid_amount` by the payment amount, in one transaction under the student
    row lock (D-40). The payment row is never touched, so its receipt number stays retired.
  - The row stores both branches: `payment_branch_id` (copied from the payment, used by the
    collection report) and `reversing_branch_id` (the branch in the top dropdown, kept for audit).
  - The reason is trimmed and must be 5–500 characters; a database CHECK enforces the same.
  - `ux_reversals_payment_id` allows one reversal per payment. The handler checks first and returns
    409 `PAYMENT_ALREADY_REVERSED`; if that check were ever bypassed, the index violation maps to
    the same 409. Reversals take no receipt number, so no counter lock is needed.
  - Reversals have no PUT, PATCH or DELETE route (405).
- **Why:** Money taken at Mirpur and reversed by a cashier at Uttara still has to leave Mirpur's
  totals, or both branches' reports would be wrong. Keeping the reversing branch answers "who
  undid this?" without changing the report.
- **Evidence:** `ReversalTests.A_reversal_raises_the_due_and_records_reason_time_and_branch`,
  `ReversalTests.The_payment_row_is_byte_identical_after_the_reversal`,
  `ReversalTests.Ten_simultaneous_reversals_reverse_once`,
  `ReversalTests.Payments_and_reversals_at_the_same_moment_keep_the_balance_exact`,
  `ReversalTests.A_reversed_receipt_number_is_never_issued_again`.

## 5. Idempotency

### D-42 Idempotency keys: required, fingerprinted, permanent in the database (FR-PY-08, FR-UI-02)
- **Decision:**
  - `POST /students/{id}/payments` **requires** an `Idempotency-Key` header of 1–64 visible ASCII
    characters (a UUID fits). Missing or unusable gives 400 `IDEMPOTENCY_KEY_REQUIRED`, checked
    before the body.
  - The request is fingerprinted: SHA-256 of student, amount, `receivedAt` (as a UTC instant, or
    "none") and branch. Writing the same instant as `+06:00` or `Z` is the same request.
  - **Same key, same request:** 200 with the original body, byte for byte, and the header
    `Idempotent-Replayed: true`. The first request got 201.
  - **Same key, different request** (another amount, another student): 422 `IDEMPOTENCY_KEY_REUSED`.
  - The truth is the unique `payments.idempotency_key` column, kept forever. Redis holds
    `idem:payment:{key}` → fingerprint + response for 24 h as a fast path. It is written only after
    commit.
  - Only successful payments store their key. A refused request (422 over-due, 400 future time)
    leaves nothing behind, so fixing the input and resending with the same key is evaluated afresh.
  - A replay never re-checks the time rules: a retry three days later still returns what happened.
  - The same key racing on two students: one insert wins; the other hits the unique index, re-reads
    the stored payment and gets 422.
- **Why:** A cashier's retry after a dropped response must never charge twice, and a client bug that
  reuses a key for different money must be loud, not silently answered with someone else's receipt.
  Requiring the header (rather than generating one server-side) is the only way the server can tell
  a retry from a second payment.
- **Rejected:** Treating a missing key as "not idempotent": a client that forgets it would lose
  double-charge protection without noticing. Keeping keys only in Redis: a retry after 24 h, or
  after Redis restarts, would charge again.
- **Evidence:** `Application/Features/Payments/RecordPayment.cs`, `Common/Idempotency/IdempotencyKey.cs`,
  `PaymentTests.Resending_a_key_returns_the_original_response_with_200_and_no_second_payment`,
  `PaymentTests.Reusing_a_key_for_a_different_payment_returns_422`,
  `PaymentConcurrencyTests.The_same_key_sent_ten_times_at_once_creates_one_payment`,
  `PaymentConcurrencyTests.The_same_key_racing_on_two_students_pays_only_one`.

### D-47 Reversals: the idempotency check comes before the "already reversed" check
- **Decision:** Reversals use the same `Idempotency-Key` rules as payments (D-42), with their own
  `ux_reversals_idempotency_key` index and Redis key `idem:reversal:{key}`. Inside the
  transaction, after locking the student, the key is looked up **before** checking for an existing
  reversal. The fingerprint is (payment id, trimmed reason, branch id).
- **Why:** A cashier whose network dropped after a successful reversal retries with the same key.
  Checking "already reversed" first would answer 409 to a request that in fact succeeded; checking
  the key first replays the original 201 body with 200. A different reversal attempt (a new key)
  still gets 409.
- **Evidence:** `ReversalTests.Resending_the_key_replays_with_200_not_409_and_a_changed_reason_is_refused`
  (from Redis and, after a flush, from the database).

## 6. Time and reporting

### D-12 Store UTC; compute business days in Dhaka (BR-09)
- **Decision:**
  - Every instant is stored as UTC `timestamptz`.
  - A "day" is a Dhaka calendar day, turned into a half-open UTC range by `DhakaTime.DayRangeUtc`.
  - The API container deliberately runs with `TZ=America/New_York`.
- **Why:** Range queries keep using indexes. Running in a foreign time zone proves nothing depends
  on the server's clock settings.
- **Evidence:** `DhakaTimeTests`, `docker-compose.yml`.

### D-13 JSON timestamps: written in Dhaka time, must arrive with an offset
- **Decision:** Every `DateTimeOffset` is written as `2026-12-10T11:30:00+06:00`. Incoming
  timestamps without an explicit offset are rejected with a field-level 400.
- **Why:** Output is unambiguous and matches what cashiers read. Never guessing the time zone of
  input removes a whole class of off-by-6-hours bugs.
- **Evidence:** `Api/Infrastructure/Json/DhakaDateTimeOffsetConverter.cs`, `JsonTimeTests`.

### D-43 Backdating: today or yesterday in Dhaka, never the future (BR-10, BR-14; requirements-doc decision "Backdated receivedAt")
- **Decision:** `receivedAt` is optional and defaults to the server time. When sent, it must carry
  an offset (D-13), must not be later than now (400 `RECEIVED_AT_IN_FUTURE`) and its **Dhaka date**
  must be today or yesterday (422 `RECEIVED_AT_TOO_OLD`). So at 00:30 on 10 Dec in Dhaka (still 9 Dec
  in UTC), 9 Dec 00:00 is allowed and 8 Dec 23:59:59 is not.
- **Why:** A cashier who forgot to enter last evening's cash can still do it the next morning, but
  older days, whose collection reports may already be printed, cannot be changed quietly. "Future"
  is a 400 because the value can never be right; "too old" is a 422 because it is a business limit
  that could change (with day close, EX-06, it would become "not a closed day").
- **Evidence:** `PaymentTests.Backdating_allows_yesterday_from_midnight_dhaka_but_not_the_day_before`,
  `PaymentTests.A_received_time_in_the_future_returns_400_but_now_is_fine`.

### D-49 The collection report lists only what happened on that day (FR-CL-01..05, BR-13)
- **Decision:**
  - `GET /branches/{id}/collections?date=YYYY-MM-DD` returns the branch, the date, a summary
    (`paymentCount`, `grossCollected`, `reversalCount`, `totalReversed`, `netCash`) and two lists.
  - **Payments:** taken at this branch with `received_at` inside the Dhaka day
    (`DhakaTime.DayRangeUtc`, a half-open UTC range that uses `ix_payments_branch_id_received_at`).
  - **Reversals:** made inside the Dhaka day of payments whose **original** branch is this one
    (`payment_branch_id`, D-46), whatever day the payment was taken. Each row also shows when the
    payment was originally received and which branch reversed it.
  - Payment rows carry **no current status**. A reversal is a fact of the day it was made, so a
    reversal tomorrow adds a row to tomorrow's report and leaves today's byte-for-byte unchanged.
  - No `date` means today in Dhaka. A malformed or impossible date (`2026-02-30`) is 400
    `INVALID_DATE` with a `date` field error; an unknown branch is 404; future dates are allowed
    and are simply empty.
  - Totals are summed in C# from the rows already loaded rather than in SQL as the plan first
    said: one branch-day is at most a few hundred rows, and this saves two round trips with the
    same result.
- **Why:** A cashier reconciles the drawer against the printed report each evening. If a later
  reversal could change that printout, yesterday's reconciled sheet would stop matching the system.
- **Evidence:** `CollectionReportTests.Payments_at_23_59_59_and_00_00_00_Dhaka_land_on_their_own_days`,
  `CollectionReportTests.A_later_reversal_at_another_branch_counts_today_under_the_original_branch_and_leaves_yesterday_alone`,
  `CollectionReportTests.No_date_means_today_in_Dhaka`. Day boundaries never read the host time
  zone; the API container runs with `TZ=America/New_York` on purpose.

### D-55 Due report: the admission branch owns the due; as-of uses `received_at` (FR-DR-01..04)
- **Decision:**
  - `GET /branches/{id}/due-report` groups the students **admitted** at the branch by program:
    students, payable, paid, due and students with due > 0, plus totals. Payments taken at any
    branch count (FR-DR-03). Without `asOf` it reads each student's stored `paid_amount` (D-41).
  - `?asOf=YYYY-MM-DD` gives the position at the end of that Dhaka day: students admitted before
    then, paid = payments **received** before then − reversals **made** before then.
  - A backdated payment (entered on the 11th, received on the 10th) therefore counts in the as-of
    10th report. The as-of report answers "what did students owe at close of that business day",
    not "what did the system show then". A reversal cannot fall before its payment's
    `received_at`, so paid never goes negative.
  - `asOf` uses the same strict date parsing as the collection report (400 `INVALID_DATE`,
    keyed on `asOf`). Programs with no students at the branch are left out.
  - One row per student is loaded and grouped in C#: one branch has at most a few thousand
    students, and the same code serves both modes.
- **Why:** The brief's "Admission branch" decision gives the due to the branch that admitted the
  student; the cashier's received time is the business fact, the same rule the collection report
  uses (D-49).
- **Evidence:** `DueReportTests` (payments at Uttara counted for Mirpur, later admissions, payments
  and reversals left out of an earlier `asOf`, the backdated payment counted, totals).

## 7. API contract choices

### D-14 Errors: problem+json with a code catalogue
- **Decision:** Every error is RFC 7807 with:
  - `code`: stable and machine-readable (catalogue in the plan, §3.4)
  - `detail`: plain language, safe to show as-is
  - `errors`: optional, per field, in camelCase
  - `traceId`: equals `X-Correlation-Id`

  Error handling:
  - Malformed JSON → 400 `BAD_REQUEST`.
  - A wrong JSON type → 400 `VALIDATION_FAILED`, keyed by the JSON path.
  - Unexpected errors → 500 with a generic message; internal details are only logged.
  - Binding failures throw in **every** environment (`ThrowOnBadRequest = true`), so Production
    returns the same shape as Development.
- **Why:** The UI can show any error directly (FR-UI-04), and support can find the request in the
  logs from the id the user sees.
- **Evidence:** `GlobalExceptionHandler.cs`, `ErrorPipelineTests`.

### D-25 A duplicate names the field it collides on
- **Decision:** A 409 for a duplicate (for example `BRANCH_CODE_TAKEN`) carries `errors` with the
  clashing field, just like a 400. The pre-check and the database-constraint backstop return the
  same code and field.
- **Why:** The form shows "Branch code 001 is already used" next to the Code input, with no
  per-error mapping in the UI.
- **Evidence:** `ConflictException.ForField`, `ConstraintErrors.cs`,
  `BranchTests.Racing_duplicates_give_one_201_and_one_clean_409`, `BranchSetup.test.tsx`.

### D-36 Student list: one paged envelope, digits mean mobile (FR-SL-01..05)
- **Decision:**
  - `GET /students` always returns `{ items, page, size, totalItems, totalPages }` (20 per page by
    default, at most 100; D-15). "List all students" is the same endpoint with no filters.
  - `q` made only of digits (spaces, dashes and a leading `+` allowed) is a **partial mobile**
    match; `+880…`/`880…` is read as `0…`, so a pasted international number still finds the
    student. Anything else is a **case-insensitive partial name** match, with spaces collapsed like
    stored names. Both are `LIKE '%…%'`, served by the trigram indexes on `lower(name)` and
    `mobile`. `%`, `_` and `\` typed in the search are matched literally.
  - Filters `branchId` (admission branch), `programId` and `hasDue` (`true` = due > 0, `false` =
    fully paid) combine with the search.
  - `sort` is one of `name`, `due`, `admittedAt`, each with an optional `-` for descending; the
    default is `name`. Every sort ends with the id, so equal names or dues never repeat or skip a
    row between pages. An unknown `sort` or a search over 100 characters is a 400 with the field
    named: unlike page numbers, these only come from code, so a bad value is a bug to surface.
- **Why:** One envelope keeps every list screen the same. Splitting on "all digits" avoids a
  separate search-type control and matches how front-desk staff search.
- **Evidence:** `ListStudents.cs`, `StudentListTests` (search, wildcards, filters, each sort,
  stable paging, clamping).

### D-37 The ledger response is fixed before payments exist (FR-SD-01..03)
- **Decision:** `GET /students/{id}` returns `{ student, payments, reversals }`. Payments carry
  receipt number, amount, received and recorded time, branch, status (`Active`/`Reversed`) and the
  due after the payment; reversals carry the original receipt, amount, reason, time, reversing
  branch and due after. Until P6/P7 both lists are empty.
- **Why:** The details screen and its tests are built once against the final shape; P6 and P7 only
  fill the lists.
- **Evidence:** `StudentResponses.cs`, `StudentLedger.test.tsx`.

### D-44 Payments: branch in the body, append-only routes (FR-PY-05, FR-PY-06; requirements-doc decision "Payment branch input")
- **Decision:**
  - The paying branch is `branchId` in the JSON body: the branch in the top dropdown. It decides
    the receipt prefix and the collection report, whatever the student's admission branch.
  - `201` carries `{ payment, receiptNo, due }`, where `due` is the due right after this payment,
    and `Location: /payments/{id}`. `GET /payments/{id}` returns the receipt data.
  - Payments have no PUT, PATCH or DELETE route; those methods get 405 from routing.
  - Amounts written as JSON strings (`"5000"`) are accepted, like every other number in this API
    (ASP.NET Core's web JSON defaults); a non-number is a field error.
- **Why:** The same body shape as admission (D-33), and the branch is plainly visible in every
  request log. No route exists that could edit money, so none can be misused.
- **Evidence:** `PaymentTests.A_payment_at_another_branch_belongs_to_that_branch_and_its_receipt_series`,
  `PaymentTests.Payments_cannot_be_edited_or_deleted`, `PaymentTests.The_receipt_has_everything_a_printout_needs`.

### D-15 Paging clamps instead of rejecting
- **Decision:** `page` below 1 becomes 1. `size` is clamped to 1–100 (default 20, FR-SL-04).
- **Why:** A stale or hand-edited link should still show a page, not an error.
- **Evidence:** `PagingTests`.

### D-50 CSV export: UTF-8 with a BOM, one table that sums to net cash (FR-CL-07)
- **Decision:**
  - `&format=csv` returns `text/csv; charset=utf-8` with a UTF-8 BOM and the file name
    `collection-{branchCode}-{date}.csv`.
  - One table with a Type column: payments as positive amounts, reversals as negative amounts,
    so the Amount column sums to net cash. Times are Dhaka local. A summary block follows.
  - Fields are RFC 4180 quoted. Text starting with `=`, `+`, `-` or `@` (for example a reason a
    cashier typed) gets a leading apostrophe so Excel never runs it as a formula.
  - Any other `format` is 400 with a `format` field error.
- **Why:** Without the BOM, Excel opens UTF-8 as the local code page and Bangla names turn into
  garbage. One signed table is easier to reconcile than two tables in one file.
- **Known limit:** Excel opening the file directly shows receipt and registration numbers as
  numbers, dropping their leading zeros. Importing through Data → From Text keeps them; the JSON
  report and the print view are exact.
- **Evidence:** `CollectionReportTests` (unit: BOM, quoting, formula guard, file name; integration:
  `The_CSV_has_a_BOM_a_file_name_and_the_same_numbers`).

## 8. Caching (Redis)

### D-16 Redis is best-effort
- **Decision:**
  - Redis failures are logged and treated as cache misses.
  - `AbortOnConnectFail=false`, so the API starts without Redis.
  - The Redis health check reports **Degraded**, not Unhealthy.
- **Why:** Redis is never the source of truth for money or receipts (NFR-05). Losing it may make
  the app slower, never wrong.
- **Evidence:** `Infrastructure/Caching/RedisCacheService.cs`, `Infrastructure/DependencyInjection.cs`.

### D-26 What Redis caches, keys and TTLs (requirements-doc decision "Redis contents")
- **Decision:**

  | Key | Holds | TTL | Invalidated |
  | --- | --- | --- | --- |
  | `branches:all` | `GET /branches` | 10 min | after a branch insert commits |
  | `programs:all` | `GET /programs` (courses + current fees) | 10 min | after a program insert or a real fee change commits |
  | `idem:payment:{key}` | request fingerprint + the payment response | 24 h | never; written after commit (D-42) |
  | `idem:reversal:{key}` | request fingerprint + the reversal response | 24 h | never; written after commit (D-47) |

  Keys live in `CacheKeys.cs`. With Redis down, payments still work: replays come from the
  database (`PaymentConcurrencyTests.Payments_stay_correct_when_redis_is_down`).
- **Why:** The branch list is read on every page load (the top dropdown) and almost never changes.
  Deleting the key **after** commit means the next read sees the new branch.
- **Trade-off:** A read that started before the commit can re-cache the old list just after the
  delete. The 10-minute TTL bounds that window. A versioned key would remove it; for a list that
  changes a few times a year that was not worth the extra moving part.
- **Evidence:** `ListBranchesHandler`, `BranchTests.New_branch_is_listed_immediately_even_after_the_list_was_cached`,
  `BranchTests.List_is_served_from_the_cache`.

### D-52 Demo data goes through the real handlers (FR-CF-05)
- **Decision:** `DemoSeeder` runs after migrations when `Database__SeedDemoData=true` and the
  database has no branches. Each request is validated by the same FluentValidation validator as the
  endpoint, then passed to the same handler, with fixed idempotency keys.
  - It replays **14 days** of history (8 branches, 5 programs, 3 fee changes, ~100 students, ~150
    payments, ~10 reversals) in time order. Each handler gets a clock set to that event's moment, so
    every rule is checked as it was on that day: fee snapshots, series, paid ≤ payable, and the
    today-or-yesterday backdating rule (a few payments are entered the next morning with
    yesterday's received time). Nothing is dated after start-up.
  - Today's office hours are squeezed into the part of today that has passed, so a seed at 3 AM
    still gives today's collection report data.
  - It uses a fixed random seed, so the same start time always gives the same data.
  - A failed seed (for example two instances starting together) is logged as a warning; the API
    still starts.
- **Why:** Seed rows written straight to tables would skip fee snapshots, registration and receipt
  counters, and the paid-amount bookkeeping, and could show the reviewer states the app itself can
  never reach.
- **Evidence:** `DemoSeedTests` (the collection reports for both days add up to the students'
  paid totals).

### D-53 Request size limit and security headers
- **Decision:**
  - Request bodies are capped at 64 KB (Kestrel limit plus a Content-Length check), answered with
    413 `REQUEST_TOO_LARGE`. The largest real body, a program with all its courses, is a few KB.
  - API responses carry `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` and
    `Referrer-Policy: no-referrer`.
  - nginx serves the UI with the same headers, a `Permissions-Policy`, `server_tokens off` and a
    Content-Security-Policy whose `connect-src` is filled at container start from the API URL the
    image was built with. The headers live in one included file, because nginx drops server-level
    `add_header` lines in a location that has its own.
  - Rate limiting is not built (NFR-05 lists it as optional); it is in section 12.
- **Evidence:** `HardeningTests`; the web image was started and its headers checked with `curl`.

## 9. Frontend

### D-17 Feature folders, server state in TanStack Query, forms in react-hook-form + zod
- **Decision:** Each feature owns `types.ts`, `api.ts`, `schema.ts` and its components. zod
  schemas mirror the server rules (NFR-09), but the server stays the authority. Server field errors
  are mapped back onto the form fields.
- **Evidence:** `shared/lib/forms.ts`, `useApiMutation.test.tsx`.

### D-18 Double-submit protection in three layers (FR-UI-02)
- **Decision:**
  1. `useApiMutation.submit` holds a **synchronous in-flight lock**, so a second click is ignored
     even before React re-renders.
  2. The button is disabled and marked `aria-busy` while the request runs.
  3. One `Idempotency-Key` per payload. The same payload (e.g. a retry after a network error)
     reuses the key; a changed payload, or the next operation after success, gets a new one.
- **Why:** Any one layer can fail (a slow render, a dropped response). Together, a double-click can
  never create two payments.
- **Evidence:** `useApiMutation.test.tsx` (the double-click sends one request; a retry reuses the key).

### D-19 `datetime-local` is read as Dhaka time with string maths (FR-UI-03)
- **Decision:** `"2026-12-10T11:30"` becomes `"2026-12-10T11:30:00+06:00"` by string
  concatenation, never `new Date(localValue)`.
- **Why:** `new Date` would apply the cashier computer's own time zone.
- **Evidence:** `shared/lib/dhakaInput.ts` and its tests.

### D-38 List state lives in the URL (FR-SL-04/05, FR-DR-05)
- **Decision:** Search, branch, program, "due > 0 only", sort and page are URL search parameters
  (`/students?q=rahim&hasDue=true&sort=-due&page=2`), and the page reads its state only from the
  URL. Changing anything but the page goes back to page 1. The search waits 300 ms after typing
  stops and replaces the history entry instead of adding one per keystroke. The previous page stays
  on screen while the next one loads.
- **Why:** A filtered list can be bookmarked, shared, and linked from the due report (P9), and the
  back button returns to the same list after opening a student.
- **Evidence:** `useStudentListParams.ts`,
  `StudentList.test.tsx > restores search, filters, sort and page from a shared link`.

### D-45 The টাকা নাও form and the printable receipt (FR-SD-04/06/07, FR-RC-05)
- **Decision:**
  - The form sits on the student page behind the branch gate (FR-BR-05). It shows the current due
    and the paying branch, has a **Pay full due** button, accepts "1,500" as typed, and mirrors the
    server's amount and time rules so most mistakes never reach the server.
  - The optional received time is a `datetime-local` read as Dhaka time (D-19), limited to
    yesterday 00:00 … now.
  - Success: toast "Receipt 0010000042 issued", a link to print it, and every `students` query is
    refetched, so the balance and the payments table update without a reload.
  - The receipt is its own route, `/receipts/:paymentId`, with print styles for A5 that hide the
    app header and buttons. Receipt numbers in the payments table link to it.
- **Why:** A cashier prints straight after taking money; a separate route also lets them reprint
  any receipt later from the ledger.
- **Evidence:** `features/payments/Payment.test.tsx`, `features/payments/Receipt.test.tsx`.

### D-48 The Reverse button and its confirm dialog (FR-SD-05, FR-RV-05)
- **Decision:**
  - Each active payment on the student page has a **Reverse** button; reversed payments show a
    Reversed badge instead. Without a branch selected the button is disabled ("Choose a branch
    first").
  - The button opens the in-page `<dialog>` (never `window.confirm`), which shows the receipt
    number and amount and asks for a reason, validated as it is typed.
  - Submit locks and carries one key per payload, so a double-click reverses once and a retry
    reuses the key. On success: toast, dialog closes, ledger refreshes.
  - On 409 (someone reversed it first) the dialog closes and the ledger refreshes, so the stale
    button disappears.
- **Why:** The same three-layer double-submit protection as payments (D-18), and the cashier sees
  exactly what they are undoing before they confirm.
- **Evidence:** `Reversal.test.tsx` (8 tests), `Receipt.test.tsx` "marks a reversed receipt".

### D-51 The দৈনিক collection screen (FR-CL-06, FR-CL-07)
- **Decision:**
  - The branch is the top dropdown; the date sits in the URL (`/collections?date=2026-12-09`),
    defaulting to today in Dhaka, so a report can be bookmarked or shared (as in D-38). A malformed
    date in the URL falls back to today.
  - Summary cards, a payments table (receipt links to the printable receipt) and a reversals table
    with negative amounts, the original payment time and the reversing branch.
  - **Print** uses print CSS on an A4 landscape named page (receipts stay A5). **Download CSV** is a
    plain link to the CSV endpoint.
  - Taking or reversing a payment invalidates the report queries as well as the student queries,
    so an open report refreshes.
- **Evidence:** `CollectionReport.test.tsx` (8 tests).

### D-54 UI audit against FR-UI-01..06 (P9)
- **Method:** a separate Docker stack (own ports and volume) with the demo seed, driven in a real
  browser.
- **Checked and passing:**
  - **FR-UI-02:** a double-click on টাকা নাও made one payment; the Reverse dialog reversed once.
  - **FR-UI-04:** with the API stopped, every screen showed "Cannot reach the server…" with a Retry
    button after the query retries, and a save showed the same message as a toast; Retry recovered
    once the API was back. No blank page.
  - **FR-UI-05/06:** lakh grouping and the "Receipt … issued/reversed" toasts.
- **Found and fixed:**
  - Negative money (net cash after reversals) showed as `৳ -17,900`. `formatTaka` now writes
    `−৳ 17,900`, in red, everywhere.
  - After a reversal, the "Receipt … issued" line from that payment stayed above the form. It now
    shows only while the due is still what that payment left.
- **Not checked in the browser:** a non-Dhaka browser time zone (FR-UI-03). Every date and time is
  formatted with `timeZone: 'Asia/Dhaka'` and covered by `time.test.ts`; the API container already
  runs in New York time.

### D-56 The due report screen (FR-DR-04, FR-DR-05)
- **Decision:** A "Due report" tab for the branch in the top dropdown: total cards, a table by
  program, and an optional as-of date kept in the URL (`/due-report?asOf=2026-12-10`) with a
  "Show current" button. Clicking a row (or Enter on it) opens
  `/students?branchId=&programId=&hasDue=true`. With an as-of date the screen says the list shows
  today's due, since the student list is always current.
- **Evidence:** `DueReport.test.tsx` (6 tests).

### D-58 Visual design: one plain stylesheet from the design handoff
- **Source:** `designs/fee-due-ledger-design/` (artboards plus `ledger.css`). `src/index.css` is
  that stylesheet verbatim, plus an "app glue" section for the states the static mock-ups do not
  show (native `<dialog>` and its backdrop, skeletons, print rules). No CSS framework and no CSS
  modules: one file, design tokens as CSS variables.
- **Light and dark:** the tokens hang off `.ledger.theme-light` / `.theme-dark` on `<html>`, so
  toasts and the modal dialog get them too. The first visit follows the operating system; the
  sidebar toggle is stored in `localStorage` (`feeledger.theme`). Paper does not follow the screen
  theme: the printed collection report is black on white, and the receipt is always white paper.
- **Behaviour is unchanged:** same API calls, validation, labels and messages. The design added
  only display text: receipt amount in words (lakh/crore grouping, `takaInWords`), card captions,
  "% collected" meters and table total rows. Five tests were updated for that text and nothing else.
- **Layout:** a top navbar carries the panel name ("Udvash Office Panel"), the Dhaka-time note and
  the theme toggle. The branch box sits top right, just under the navbar, where every screen's
  "Select your branch first" prompt points; the left sidebar holds only the page links. On phones
  the sidebar becomes a strip under the navbar. None of these print.
- **Native controls stay native:** `<select>`, date inputs, checkboxes and `<dialog>` are styled,
  not replaced, so keyboard use and screen readers behave as before.
- **Phone layout renders one view:** under 640 px the student list shows cards instead of the
  table (`useMediaQuery`), never both, so screen readers do not hear every student twice.
- **Printing:** the receipt prints on A5 portrait (`@page receipt`) as an Onnorokom Edtech money
  receipt in the panel's green and orange. Its colours are fixed (not theme tokens) and printed
  exactly (`print-color-adjust: exact`); on a black-and-white printer they fall to readable greys.
  **A receipt is always exactly one page.** In print it is pinned to the A5 content box
  (128mm wide, 186mm tall: 4mm short of the 190mm box, so rounding or a printer margin cannot
  spill a blank page) with overflow hidden, and uses a compact layout. Free-text values (names,
  program, branch, cashier) are held to two lines with an ellipsis. Ids (registration number,
  transaction id) get three lines, enough for the longest the API accepts, so they always print
  in full. Checked by printing to PDF in headless Chrome, in English and Bangla: a normal receipt,
  and a reversed one with every field at its maximum length. Each came out as one A5 page. The daily collection report
  prints as a separate A4 landscape layout with signature lines. That layout is mounted only
  between `beforeprint` and `afterprint`, so its text is not duplicated on screen.
- **Fonts:** Inter, Hind Siliguri (Bangla) and JetBrains Mono come from Google Fonts. The nginx CSP
  now allows `fonts.googleapis.com` for styles and `fonts.gstatic.com` for fonts; nothing else was
  opened. If the desk must work without internet, self-host the three fonts and drop both entries;
  the system fonts in the stack are the fallback meanwhile.
- **Square corners:** at the user's request every box, button, input, badge and card is square
  (the radius tokens are 0). Only the loading spinner stays round, because it spins.

### D-59 English and বাংলা interface, without an i18n library
- **What:** a switch in the navbar (EN / বাংলা) changes every label, message, validation error,
  toast and the printed receipt and report. The choice is kept per browser (`feeledger.lang`) and
  sets `<html lang>`. English is the default, so existing tests run unchanged.
- **How:** `shared/i18n`. The English text is the key: `t('Due')`, `t('{n} students', { n })`, or
  `<T>Active</T>` inside column renderers. Shared components (Field, FieldError, PageHeader,
  PanelTitle, EmptyState, DataTable, Button, Dialog, toasts, errors) translate string props
  themselves, so screens pass plain English. A missing entry shows English, never a broken key.
- **Why no library:** two languages, no plural rules worth the name in Bangla, and no lazy
  loading needed; about 300 strings in one typed object. Adding react-i18next would have meant a
  new dependency and keys that hide the text being translated.
- **Validation and server messages** stay English in the code and on the wire (the API contract and
  logs do not change). The error line translates known messages; ones with numbers or names in
  them (“Amount 8000 is more than the current due of 7300.”) go through a short list of patterns.
  A server message nobody listed is shown in English.
- **Not translated:** data (names, programs, branch names), amounts, receipt numbers and dates keep
  Latin digits and English month names in both languages, so a cashier reads the same figures as
  the receipt series and the CSV. The receipt writes the amount in Bangla words in Bangla mode
  ("এক লক্ষ পঁচিশ হাজার টাকা মাত্র"), with tests.
- **Guard:** `bn.test.tsx` scans the source and fails when a string shown in the UI has no Bangla
  entry, or when a translation drops a `{placeholder}`.
- **Bangla typography:** letter-spacing is switched off in Bangla mode; it splits conjuncts.

### D-60 Stretch features (P12): what was built and how it stays additive
Every item is an additive migration (`AddAuditLog`, `AddPaymentMethodAndCashiers`); no Must path,
status code or immutability rule changed, and every new request field is optional.

- **EX-10 Audit log.** An EF Core `SaveChanges` interceptor writes one `audit_log` row for every
  row EF inserts or updates, in the same transaction as the change, so log and data never
  disagree. A new row stores its values; an update stores only the changed fields as
  `{ old, new }` (a payment shows the student's `paidAmount`/`due` moving). Idempotency keys and
  fingerprints are left out as plumbing; counters changed by raw SQL are left out as counters, not
  facts. The actor is the cashier on a payment or reversal in the same save, else "Office" (no
  login yet, EX-01). `GET /audit-log?entityType=&entityId=&page=` reads it, newest first; there is
  no write endpoint. `at` is the time the row was written, so the demo seed's history shows the
  seed time, not the simulated day.
- **EX-03 Payment method.** `method` (Cash, bKash, Nagad, Rocket, Card, Bank; default Cash) and
  `transactionId` (required for every method but Cash, spaces removed, upper-cased). A transaction
  id pays one receipt only: a pre-check gives 409 `TRANSACTION_ID_USED`, and a partial unique index
  on `(method, transaction_id)` is the race-safe backstop. CHECK constraints keep method and id
  consistent in the database too. The collection report adds `summary.byMethod` (collected,
  reversed by the original payment's method, net); `netCash` keeps its meaning (all methods) so
  older clients read the same number. CSV columns Method, Transaction id, Cashier are appended at
  the end, so existing column positions do not move.
- **EX-02 Cashiers.** A per-branch list (`GET/POST /branches/{id}/cashiers`, names unique per branch
  ignoring case). The desk picks the cashier once in the box at the top right (remembered per
  branch in the browser); payments and reversals send `cashierId`, and the server checks the
  cashier works at the branch taking the money (422 `CASHIER_NOT_AT_BRANCH`). Each row keeps the id
  **and a copy of the name**, so the receipt prints who took the money even after a rename. A
  branch with no list works exactly as before; once it has one, the UI will not take money until a
  cashier is picked. The API keeps `cashierId` optional so the original contract still works.
- **Idempotency stays compatible.** A plain cash payment (or reversal) with no cashier hashes to the
  same fingerprint as before P12, so a retry across the upgrade still replays; the extra fields are
  added to the hash only when used, so changing the method on a retry is a reused key (422).
- **EX-12 CSV export.** `GET /students?...&format=csv` exports every row the filters match (not one
  page, capped at 100,000), and `GET /branches/{id}/due-report?format=csv` exports the report with
  totals. Both share one writer with the collection CSV (`CsvFile`): UTF-8 BOM, CRLF, RFC 4180
  quoting and the formula-injection guard.
- **EX-05 QR on the receipt.** The footer carries a QR code of the receipt's own page
  (`/receipts/{id}`), so a scan shows the live record, including a later reversal. Made with the
  `qrcode` package (MIT, added with the user's approval) as SVG, so it prints sharp on A5;
  error-correction level M survives a crease or smudge. If encoding fails the code is simply left
  out; the receipt number is printed anyway. A test checks the code holds exactly that URL.
- **Not built (cut line):** EX-06 (day close); see §12.

## 10. Testing

### D-20 Integration tests on real PostgreSQL and Redis
- **Decision:**
  - Testcontainers starts PostgreSQL 17 and Redis 7 once per run.
  - Before each test, Respawn empties the database, Redis is flushed, and a settable `TestClock`
    is reset.
  - Probe endpoints, registered only in the test host, exercise the shared pipeline.
- **Why:** Concurrency, constraints and time-zone behaviour are only believable on the real
  engines.
- **Rejected:** The library `FakeTimeProvider`, because it cannot move backwards, which day-boundary
  tests need. The EF in-memory provider, because it has no row locks, constraints or `timestamptz`.

### D-21 Frontend tests mock the network, not the code
- **Decision:** MSW intercepts `fetch` with `onUnhandledFrame: 'error'`, so a request without a
  handler is reported as an error. Components are tested through user events.

### D-22 Continuous integration
- **Decision:** GitHub Actions runs three jobs on every push and pull request:
  - backend: build plus all tests, including Testcontainers
  - frontend: typecheck, lint, test, build
  - Docker: image build

### D-57 Load test: two instances, five scenarios at once, then SQL checks (FR-LT-01..05, NFR-01..04, NFR-06)
- **Setup:** `loadtest/run.sh` starts its own stack: two API instances (Production mode, server time
  zone New York, 40 database connections each) behind nginx round-robin, PostgreSQL on tmpfs,
  Redis, and k6 0.54 on the same Docker network. It waits until **each** instance answers before
  sending traffic, runs k6, runs `checks.sql`, adds 100k students and times search, writes
  `loadtest/results/<run>.md`, and removes the stack.
- **Scenarios, all at the same time:** 10 payments/s for 3 minutes across 3 branches and 300
  students (600/min against the 500/min target); 50 VUs paying one student until the due is used
  up; ~20% failing requests (over-due, `1500.5`, future `receivedAt`, unknown student) mixed into the
  same branches; one key sent 5x at once (30 times); 10 reversals of one payment at once (21 times).
  k6 checks every answer, not only the status.
- **Pass criteria:** p95 under 300 ms for the throughput scenario; no 5xx anywhere; every check
  passes; and every `checks.sql` violation count is 0: receipt series gap-free per branch (count =
  max serial = counter), receipt numbers match code + serial, `paid_amount` equals payments minus
  reversals and never exceeds payable, at most one reversal per payment.
- **nginx retries a POST on the other instance only if it could not connect.** This is safe because
  every payment and reversal carries an idempotency key (D-42); the request cannot be applied twice.
- **Not measured:** separate machines (everything shares one laptop CPU, so latency includes k6 and
  PostgreSQL competing for it), long soak runs, Redis failure during load (covered by
  `PaymentConcurrencyTests`), and the UI. The hot-student scenario is deliberately contended (50
  requests queue on one row lock), so its latency is reported but not held to the 300 ms target.
- **Evidence:** `loadtest/results/` and the README "Load test results" section.

## 11. Trade-offs accepted

- **Sequential integration tests:** they share one API host and database and run one after
  another. That is simpler and deterministic, but slower than parallel databases per test class.
- **Probe routes live in the test assembly only.** They are never mapped in the real app.
- **One counter row per branch serialises that branch's payments.** Simple and provably gap-free;
  the cost is that payments at one branch commit one after another. A branch takes a few payments a
  minute, so this is far below any limit (the P11 load test measures it).
- **Idempotency keys are global, not per student.** A client must not reuse a key across students;
  doing so is refused (422), never mis-answered.

## 12. What changes in production

- Authentication and roles (Admin, Cashier, Branch Manager, Auditor) with branch scoping (EX-01).
  The branch dropdown would become the user's assigned branch.
- Secrets from a vault or secret store instead of environment defaults; TLS termination at the edge.
- Database migrations run as a separate deploy step, not on application start.
- OpenTelemetry traces and metrics alongside the structured logs; alerting on 5xx rates and
  receipt-gap checks.
- Rate limiting on write endpoints; PostgreSQL backups with point-in-time recovery.
- **SMS receipts through an outbox.** The payment transaction writes an `outbox` row; a worker
  sends the SMS and retries, so a slow or failed SMS gateway never blocks or rolls back a payment.
- **Read replica for reports.** Collection and due reports and CSV exports read from a replica, so
  month-end reporting does not compete with the row locks on the payment path.
- **EX-06 Day close (not built in P12).** A `day_closes` row per branch and Dhaka date: counted cash
  entered by the cashier, expected = that day's Cash net from `byMethod`, difference shown as
  shortfall/excess, closed by the named cashier. A closed day blocks backdated payments into it
  (BR-14 then reads "today, or yesterday if not closed") and reversals still count on the day they
  happen, so a closed day's report never changes.
- **Audit log hardening.** Revoke UPDATE/DELETE on `audit_log` from the application role, add a
  per-row hash chain, and partition by month once it grows.
