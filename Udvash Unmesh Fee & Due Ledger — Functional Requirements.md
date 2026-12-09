# Udvash/Unmesh Fee & Due Ledger — Functional Requirements

Dec 10, 2026 · @Zunaed Sazzad Tonay

## Overview

The system is a branch-aware fee and due ledger for a nationwide coaching network (modelled on Udvash/Unmesh). Admins set up branches, programs and courses. Cashiers admit students and collect fees at any branch counter. Every taka is traceable through gap-free receipts, reversals and a daily collection report that never changes after the fact.

This document lists the functional requirements (FR), business rules (BR) and non-functional requirements (NFR) needed to cover every task in the take-home brief (due 12 December 2026, 11:59:59 PM). It also adds extra features (EX) that fit a real coaching authority panel. Requirements marked **Must** come from the brief; **Should** and **Could** are additions.

**Domain mapping (brief → coaching panel)**

| Brief term | Udvash/Unmesh meaning | Example |
| --- | --- | --- |
| Branch | Coaching centre | Farmgate, Mirpur, Chattogram GEC, Rajshahi |
| Program | Yearly batch / program | HSC 2027 Academic, Medical Admission 2027 |
| Course | Subject or module with its own fee | Physics, Chemistry, Biology, Model Test |
| Discount % | Scholarship or old-student waiver | 15% for previous-batch students |
| Cashier | Front-desk / accounts officer | One of several per branch |
| Receipt | Money receipt (মানি রিসিট) | 10 digits, branch-identifiable |

**Stack (fixed by the brief):** C# on .NET 8+, PostgreSQL, Redis, React 18+ (JS or TS). Backend listens on `http://localhost:8080`. DB, Redis and the frontend's API URL are all set by environment variables. Repo holds `backend/` and `frontend/` folders.

**Out of scope (per brief):** login and authentication, visual polish. Branch is chosen from a dropdown at the top of the page.

## Actors and roles

The brief has no login, so roles are logical: the UI shows Admin and Cashier screens to everyone. Branch Manager and Auditor are extra roles for when authentication is added later (EX-01).

| Actor | Source | Can do |
| --- | --- | --- |
| Admin (central accounts / HQ) | Brief | Create branches, create programs with courses, change course fees, view all reports |
| Cashier (branch front desk) | Brief | Pick own branch, admit students, take payments, reverse payments with a reason, view the daily collection |
| Branch Manager | Extra | Approve reversals above a limit, close the day, view branch due report |
| Auditor | Extra | Read-only access to ledgers, receipt sequences, reversals and the audit log |
| Student / Guardian | Extra | Receive SMS receipt; no panel access |

## Core functional requirements

There are 68 requirements in 11 modules. Every Must traces back to a line in the brief (see the traceability matrix below).

### M1. Branch management (Setup screen)

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-BR-01 | Admin creates a branch with a name and a unique numeric branch code (3 digits, 001–999). The code becomes the receipt prefix. | Must | POST /branches |
| FR-BR-02 | Branch name is required and unique (case-insensitive). A duplicate name or code returns 409 with a clear message. | Must | POST /branches |
| FR-BR-03 | List all branches with name and code. | Must | GET /branches |
| FR-BR-04 | A branch dropdown sits at the top of every page. The chosen branch is used for every payment and is remembered across page reloads. | Must | UI |
| FR-BR-05 | If no branch is chosen, payment and report actions are disabled with the hint "Select your branch first". | Must | UI |

### M2. Program and course setup (Setup screen)

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-PG-01 | Admin creates a program (e.g. "HSC 2027 Academic Batch") together with one or more courses, each with a name and a fee, in one atomic request. | Must | POST /programs |
| FR-PG-02 | A program needs at least one course. Course names are unique within a program. Fees are whole taka, 0 or more. | Must | POST /programs |
| FR-PG-03 | List all programs with their courses and each course's current fee. | Must | GET /programs |
| FR-PG-04 | Admin changes a course's fee from the Setup screen. | Must | PATCH /courses/{courseId} |
| FR-PG-05 | Each fee change is stored as history (old fee, new fee, time) and shown under the course. | Should | PATCH /courses/{courseId} |
| FR-PG-06 | A fee change never alters any already-admitted student's fee, discount, payable or due (see BR-03). | Must | — |

### M3. Admission (ভর্তি screen)

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-AD-01 | The form takes student name, mobile number, program, one or more courses from that program, and discount % (0–100, up to 2 decimals). | Must | POST /students |
| FR-AD-02 | The course list shows only the selected program's courses, each with its current fee. | Must | GET /programs |
| FR-AD-03 | The admission is recorded under the branch chosen in the top dropdown. | Must | POST /students |
| FR-AD-04 | Each selected course's fee is snapshotted at admission time. | Must | POST /students |
| FR-AD-05 | After saving, the screen shows course-wise fee, total fee, discount amount and payable. | Must | POST /students response |
| FR-AD-06 | Validation: name required; mobile is a Bangladeshi number (01\[3-9\] + 8 digits); at least one course; no duplicate course; every course belongs to the program; discount in range. Errors show next to the field. | Must | 400 / 422 |
| FR-AD-07 | A live preview of total, discount and payable updates as courses and discount change, using the same rounding as the server. | Should | UI |
| FR-AD-08 | The system warns (does not block) when the same mobile is already admitted to the same program. | Should | POST /students |
| FR-AD-09 | Each student gets a readable registration number (e.g. branch code + year + serial). | Could | POST /students |

### M4. Student list (Student তালিকা screen)

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-SL-01 | List all students with name, mobile, program, total payable, total paid and due. | Must | GET /students |
| FR-SL-02 | Search by name (partial, case-insensitive) or mobile (partial). | Must | GET /students?q= |
| FR-SL-03 | Clicking a row opens Student details. | Must | UI |
| FR-SL-04 | Server-side paging (default 20 per page) and sorting by name, due or admission date. | Should | GET /students?page=&size=&sort= |
| FR-SL-05 | Filters for branch, program and "due > 0 only". | Should | GET /students?branchId=&programId=&hasDue= |

### M5. Student details and ledger

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-SD-01 | Show course-wise fee (snapshot), discount, payable, total paid and due. | Must | GET /students/{studentId} |
| FR-SD-02 | Show every payment: receipt number, amount, received time, branch, status (active or reversed). | Must | GET /students/{studentId} |
| FR-SD-03 | Show every reversal: original receipt, amount, reason, reversal time, reversing branch. | Must | GET /students/{studentId} |
| FR-SD-04 | A "টাকা নাও" form takes an amount and an optional received time. | Must | POST /students/{studentId}/payments |
| FR-SD-05 | Each active payment has a "Reverse" button that asks for a reason. | Must | POST /payments/{paymentId}/reversal |
| FR-SD-06 | After a payment or reversal, totals and lists refresh without a full page reload. | Must | UI |
| FR-SD-07 | The payment form shows the current due and offers a "Pay full due" shortcut. | Should | UI |

### M6. Payment collection

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-PY-01 | Record a payment with amount, optional receivedAt, the selected branch and an idempotency key. | Must | POST /students/{studentId}/payments |
| FR-PY-02 | Amount is a whole taka greater than 0. | Must | 400 |
| FR-PY-03 | An amount above the current due is rejected with 422 and a message that states the current due. | Must | 422 |
| FR-PY-04 | receivedAt defaults to server time. A future receivedAt (in Dhaka time) is rejected. | Must | 400 / 422 |
| FR-PY-05 | A student can pay at any branch, not only the admission branch. The payment belongs to the branch where it was taken. | Must | — |
| FR-PY-06 | Payments cannot be edited or deleted. No PUT, PATCH or DELETE endpoint exists for them. | Must | — |
| FR-PY-07 | The response returns the payment, its receipt number and the updated due. | Must | 201 |
| FR-PY-08 | Resending the same idempotency key returns the original result and never creates a second payment. | Must | 200 / 201 |

### M7. Receipt numbering

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-RC-01 | Every payment gets a 10-digit receipt number: 3-digit branch code + 7-digit branch serial (e.g. 0010000042). | Must | — |
| FR-RC-02 | Serials per branch are consecutive: no gaps, no duplicates, under concurrent load and when payments fail. | Must | — |
| FR-RC-03 | The serial is taken in the same database transaction that inserts the payment. A failed or rejected payment rolls back its serial, so no number is lost. | Must | — |
| FR-RC-04 | A reversed payment keeps its receipt number. That number is never issued again. | Must | — |
| FR-RC-05 | A printable receipt shows student, program, amount, receipt number, branch and Dhaka time. | Should | GET /payments/{paymentId} |

### M8. Payment reversal

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-RV-01 | Reverse a payment with a required reason (at least 5 characters). | Must | POST /payments/{paymentId}/reversal |
| FR-RV-02 | A payment can be reversed only once. A second attempt returns 409. | Must | 409 |
| FR-RV-03 | A reversal is a new record (reason, reversedAt, reversing branch). The original payment row is never changed. | Must | — |
| FR-RV-04 | After a reversal, the reversed amount no longer counts as paid, so due goes up by that amount. | Must | — |
| FR-RV-05 | The Reverse button opens an in-page confirm dialog showing receipt and amount, never a browser alert. | Should | UI |

### M9. Daily collection report (দৈনিক collection screen)

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-CL-01 | Show a collection report for one branch and one date. | Must | GET /branches/{branchId}/collections?date=YYYY-MM-DD |
| FR-CL-02 | A payment counts on the Dhaka date of its receivedAt, under the branch where it was taken. | Must | — |
| FR-CL-03 | A reversal counts on the Dhaka date it was made, under the original payment's branch. | Must | — |
| FR-CL-04 | The report lists payments (receipt, student, amount, time) and reversals (receipt, amount, reason, time), and shows payment count, gross collected, total reversed and net cash. | Must | — |
| FR-CL-05 | Reversing an old payment later never changes that older day's report. | Must | — |
| FR-CL-06 | Branch defaults to the top dropdown and date defaults to today in Dhaka. | Must | UI |
| FR-CL-07 | Print view and CSV export for cash reconciliation. | Should | GET …/collections?format=csv |

### M10. Global UI behaviour

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-UI-01 | Every task can be done from the UI. Postman or direct DB access is never needed. | Must | — |
| FR-UI-02 | A fast double-click on "টাকা নাও" or "Reverse" creates at most one payment or reversal: the button locks while the request runs, and each form carries one idempotency key. | Must | — |
| FR-UI-03 | All dates and times show in Asia/Dhaka, whatever the cashier's computer timezone. | Must | — |
| FR-UI-04 | Every error (over-due amount, bad input, 409, server down, network failure) shows a plain-language message. No blank page and no console-only error; an error boundary catches render failures. | Must | — |
| FR-UI-05 | Money shows as whole taka in Bangladeshi grouping (৳ 1,25,000). | Should | — |
| FR-UI-06 | Success toasts confirm actions, e.g. "Receipt 0010000042 issued". | Should | — |

### M11. Configuration and delivery

| ID | Requirement | Priority | API |
| --- | --- | --- | --- |
| FR-CF-01 | Backend runs on http://localhost:8080. | Must | — |
| FR-CF-02 | PostgreSQL and Redis connections come from environment variables. | Must | — |
| FR-CF-03 | The frontend reads the backend URL from an environment variable. | Must | — |
| FR-CF-04 | Database migrations run on startup. A one-command start (e.g. docker compose up) is provided. | Should | — |
| FR-CF-05 | Optional seed data: 3 branches, 2 programs and sample students for the demo. | Could | — |

## Business and calculation rules

All money is stored as whole taka in integer columns (bigint), never as floats. All rules below are enforced on the server; the UI only mirrors them.

| ID | Rule | Example |
| --- | --- | --- |
| BR-01 | Course fees, payments and reversals are whole taka. A non-integer amount is rejected with 400. | 1500 accepted; 1500.50 rejected |
| BR-02 | discountPercent is 0–100 with at most 2 decimal places, stored as numeric(5,2). | 15, 12.5, 33.33 accepted; 12.345 or 101 rejected |
| BR-03 | Course fees are copied into the enrolment at admission. Later fee changes never touch existing students. | Physics 6000 → 7000 later; old student still owes on 6000 |
| BR-04 | Total discount = total fee × discountPercent ÷ 100, rounded to whole taka, with exact .5 rounded up. Use decimal maths with MidpointRounding.AwayFromZero. | 583 × 15% = 87.45 → 87; 875 × 10% = 87.5 → 88 |
| BR-05 | Total payable = total fee − total discount. Stored at admission, never recalculated. | 18000 − 2700 = 15300 |
| BR-06 | Course-wise discount (for display) is split in proportion to each course's fee using largest remainder, so the parts always add up to BR-04's total. | Total discount 87 split 29 / 29 / 29 |
| BR-07 | Due = total payable − sum of all payments that are not reversed. Due is never negative. | 15300 − (5000 + 3000) = 7300 |
| BR-08 | A payment larger than the current due returns 422, even when several cashiers pay for the same student at the same moment. | Due 7300; two cashiers each send 5000 → one succeeds, the other gets 422 |
| BR-09 | A "day" is a calendar day in Asia/Dhaka (UTC+6), independent of the server's timezone. Timestamps are stored in UTC (timestamptz) and converted only for day boundaries and display. | 2026-12-10 00:30 Dhaka = 2026-12-09 18:30 UTC, counted on 10 Dec |
| BR-10 | receivedAt cannot be later than the current server time. | Now 14:05 Dhaka; 14:30 rejected |
| BR-11 | Payments and reversals are append-only. A reversal is its own row linked one-to-one to a payment (unique constraint on paymentId). | Second reversal violates the constraint → 409 |
| BR-12 | Receipt number = branch code (3 digits) + per-branch serial (7 digits, zero-padded). A reversed receipt number is never reused. | Branch 001, serial 42 → 0010000042 |
| BR-13 | Collection report: payments are grouped by the payment branch and the Dhaka date of receivedAt; reversals by the original payment's branch and the Dhaka date of reversedAt. | Paid 9 Dec at Farmgate, reversed 11 Dec at Mirpur → −2000 on Farmgate's 11 Dec report |
| BR-14 | Backdating limit (proposed): receivedAt may be at most 1 day earlier than now, so closed days are not quietly changed. Record this in DECISIONS.md. | Today 10 Dec; 9 Dec allowed; 5 Dec rejected |

## API contract

The 11 required endpoints keep the brief's exact paths. Bonus and extra endpoints are added without changing them. All bodies are JSON with camelCase fields; times are ISO-8601 with offset.

**Required endpoints**

| # | Method and path | Purpose | Success | Main errors |
| --- | --- | --- | --- | --- |
| 1 | POST /branches | Create branch | 201 | 400 invalid, 409 duplicate name or code |
| 2 | GET /branches | List branches | 200 | — |
| 3 | POST /programs | Create program with courses | 201 | 400 invalid, 409 duplicate |
| 4 | GET /programs | Programs with courses and current fee | 200 | — |
| 5 | PATCH /courses/{courseId} | Change course fee | 200 | 400 invalid, 404 not found |
| 6 | POST /students | Admit student | 201 | 400 invalid, 404 program or course, 422 course not in program |
| 7 | GET /students | All students with payable, paid, due; search with ?q= | 200 | — |
| 8 | GET /students/{studentId} | Full ledger of one student | 200 | 404 |
| 9 | POST /students/{studentId}/payments | Take payment | 201 (200 on idempotent replay) | 400 invalid or future time, 404, 422 over due |
| 10 | POST /payments/{paymentId}/reversal | Reverse a payment | 201 | 400 no reason, 404, 409 already reversed |
| 11 | GET /branches/{branchId}/collections?date=YYYY-MM-DD | Daily collection | 200 | 400 bad date, 404 branch |

**Request essentials**

- Payment: `{ "amount": 5000, "receivedAt": "2026-12-10T11:30:00+06:00" (optional), "branchId": "…" }` with header `Idempotency-Key: <uuid>`. The branch could also come from a header such as `X-Branch-Id`; pick one and record it in DECISIONS.md.
- Reversal: `{ "reason": "Wrong student selected", "branchId": "…" }` with header `Idempotency-Key`.
- Admission: `{ "name", "mobile", "programId", "courseIds": […], "discountPercent": 15, "branchId" }`.

**Error format (all endpoints)**

Errors use RFC 7807 problem+json with a machine code and a human message, so the UI can show it directly: `{ "type", "title", "status": 422, "code": "AMOUNT_EXCEEDS_DUE", "detail": "Amount 8000 is more than the current due of 7300.", "errors": { "amount": […] } }`.

**Bonus and extra endpoints**

| Method and path | Purpose | Priority |
| --- | --- | --- |
| GET /branches/{branchId}/due-report | Total due of students admitted at the branch, split by program (bonus) | Should |
| GET /payments/{paymentId} | Single payment for receipt printing | Should |
| GET /branches/{branchId}/receipts/audit?from=&to= | Receipt serial range and gap check | Could |
| GET /courses/{courseId}/fee-history | Fee change history | Could |
| GET /audit-log?entity=&id= | Who did what and when | Could |
| GET /health | Liveness and readiness (DB + Redis) | Should |

## Concurrency, integrity and non-functional requirements

PostgreSQL row locks inside one short transaction guarantee correctness. Redis only speeds things up and is never the source of truth for money or receipt serials. This works with many app instances because no lock lives in process memory.

**Payment transaction (POST /students/{id}/payments)**

1. The UI locks the button and sends the request with one Idempotency-Key per form submission.
2. The server checks the key: an already-completed key returns the stored response (Redis fast path, backed by a unique idempotency\_key column in Postgres).
3. Begin transaction. `SELECT … FROM students WHERE id = @id FOR UPDATE` serialises all payments and reversals for that student across every instance.
4. Recalculate due from the database. If amount > due, roll back and return 422.
5. `UPDATE branch_receipt_counters SET last_serial = last_serial + 1 WHERE branch_id = @b RETURNING last_serial` takes the next serial under a row lock. A rollback releases it unused, so no gap appears.
6. Insert the payment with its receipt number and idempotency key, then commit. Invalidate the related Redis cache keys after the commit.

Locks are always taken in the same order (student, then branch counter) to avoid deadlocks. A PostgreSQL SEQUENCE or Redis INCR must not be used for receipts: both skip numbers when a transaction fails.

**Reversal transaction:** lock the owning student row, check that no reversal exists, insert the reversal, commit. A unique constraint on reversals.payment\_id backs this up and is mapped to 409.

| ID | Requirement | Target |
| --- | --- | --- |
| NFR-01 | No over-collection: concurrent payments for one student never push total paid above payable | 0 violations with 50 parallel requests on one student |
| NFR-02 | Gap-free receipts under load and failures | 0 gaps or duplicates after a mixed success/failure load test |
| NFR-03 | Stateless app, safe with 2+ instances behind a load balancer | Load test run against 2 instances |
| NFR-04 | Peak admission season throughput | 500 payments/min across branches with p95 under 300 ms |
| NFR-05 | Redis use: cache GET /branches and GET /programs, store idempotency results (24 h TTL), optional rate limiting. The app still works correctly if Redis is down, only slower | Documented in DECISIONS.md |
| NFR-06 | Indexes on students (name, mobile), payments (student\_id), payments (branch\_id, received\_at) and reversals (reversed\_at) | Student search under 200 ms at 100k students |
| NFR-07 | Automated tests: unit tests for rounding, discount split and day boundaries; integration tests with real Postgres (Testcontainers) for concurrency, 409 and 422 | Run by one command in README |
| NFR-08 | Structured logs with a correlation id per request; health endpoint checks DB and Redis | — |
| NFR-09 | Input validation on both client and server; the server is the authority | — |

## Bonus features (optional in the brief)

Both bonuses are worth doing: the due report reuses the ledger queries, and the load test proves NFR-01 to NFR-04.

**Branch due report**

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-DR-01 | For one branch, show the total due of all students admitted at that branch, split by program. | Should |
| FR-DR-02 | Each program row shows students, total payable, total paid (net of reversals), total due and students with due > 0. | Should |
| FR-DR-03 | Due counts payments taken at any branch. The admission branch owns the student's due. | Should |
| FR-DR-04 | Optional as-of date: due as of the end of a Dhaka day, using payments and reversals up to that moment. | Could |
| FR-DR-05 | Clicking a program row opens the student list filtered to that branch, program and due > 0. | Could |

API: `GET /branches/{branchId}/due-report?asOf=YYYY-MM-DD` returns `{ branch, asOf, programs: [{ programId, name, students, payable, paid, due, studentsWithDue }], totals }`.

**Load test**

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-LT-01 | A script (k6 or NBomber) that seeds branches and students, then fires concurrent payments, including many at the same student and at the same branch. | Should |
| FR-LT-02 | Mix in failing requests (over-due amounts, bad input) to prove that failures leave no receipt gaps. | Should |
| FR-LT-03 | Fire duplicate requests with the same Idempotency-Key and concurrent reversals of one payment. | Should |
| FR-LT-04 | After the run, a SQL check script verifies: no gaps or duplicates per branch, no student with paid > payable, at most one reversal per payment. | Should |
| FR-LT-05 | README records the machine, instance count, throughput, p50/p95/p99 latency, error breakdown and the check results. | Should |

## Extra features beyond the brief

Build the Should items only after every Must works. The rest fit a real coaching authority panel and can go in DECISIONS.md under "what I would add in production". None of them may break a Must rule, such as the brief's exact API paths, the no-login UI, gap-free receipts or immutable payments.

| ID | Feature | Why it matters for a coaching network | Priority |
| --- | --- | --- | --- |
| EX-02 | Cashier name on every payment and reversal, picked from the branch's cashier list (no login needed) | Tells you who took or reversed the money when cash does not match | Should |
| EX-03 | Payment method (Cash, bKash, Nagad, Rocket, Card, Bank) with transaction ID; collection report split by method | Branches reconcile physical cash separately from mobile money | Should |
| EX-05 | Printable money receipt (A5 or thermal) with a QR code linking to the receipt number | Students and guardians expect a paper receipt | Should |
| EX-06 | Day close: the cashier enters counted cash, the system shows any shortfall or excess, and the closed day blocks backdated payments | Turns "check the cash daily" into a recorded step | Should |
| EX-09 | Discount categories (old student, sibling, merit scholarship, staff ward) with a maximum % per category and a required note | Stops arbitrary discounts at the counter | Should |
| EX-10 | Audit log of every write: who, when, old value, new value (fee changes, admissions, payments, reversals) | Needed for HQ audits and disputes | Should |
| EX-12 | CSV/Excel export of the student list, due report and collection report | Accounts teams work in Excel | Should |
| EX-01 | Login with roles (Admin, Cashier, Branch Manager, Auditor) and branch scoping | Production must not let anyone pick any branch | Could |
| EX-04 | SMS receipt to the student's or guardian's mobile through a queued SMS gateway | Guardians confirm payment and fraud gets harder | Could |
| EX-07 | Reversals above a threshold (e.g. ৳ 5,000) need branch manager approval | Reversal is the main way cash goes missing | Could |
| EX-08 | Instalment plan with due dates, an overdue list and reminder SMS | Most students pay in 2–4 parts | Could |
| EX-11 | HQ dashboard: today's collection by branch, top dues, enrolment by program | One-screen view for management | Could |
| EX-13 | Bulk student import from CSV | Moving old-batch students in | Could |
| EX-14 | Bangla/English toggle and Bangla numerals | Front-desk staff often prefer Bangla | Could |
| EX-15 | Add a course after admission as a new enrolment line at the current fee | Students often add Model Test or extra subjects later | Could |
| EX-16 | Refund (admission cancelled) as a separate flow from reversal, with approval | A refund is a valid cash-out, not a mistake | Could |
| EX-17 | Transfer a student's admission branch | Students relocate mid-year | Could |

## Traceability matrix

Every requirement in the brief maps to at least one FR, BR or NFR below. Use this as the final checklist before submitting.

| Brief section | Brief item | Covered by |
| --- | --- | --- |
| 1.2 Technology | .NET 8+, PostgreSQL, Redis, React 18+ | Overview, NFR-05 |
| 1.2 Technology | Backend on :8080; DB, Redis and API URL set by env vars | FR-CF-01 to FR-CF-03 |
| 1.3 UI | No login; branch dropdown; payments under that branch | FR-BR-04, FR-BR-05, FR-PY-05 |
| 1.3 Setup screen | Create branch, program with courses; change course fee | FR-BR-01 to 03, FR-PG-01 to 04 |
| 1.3 Admission screen | Name, mobile, program, multiple courses, discount %; show course-wise fee, discount, payable | FR-AD-01 to 06, BR-04 to 06 |
| 1.3 Student list | Program, payable, paid, due; search by name or mobile | FR-SL-01 to 03 |
| 1.3 Student details | Ledger, payments and reversals, payment form with optional time, Reverse with reason | FR-SD-01 to 06 |
| 1.3 Daily collection | Report by branch and date | FR-CL-01, FR-CL-04, FR-CL-06 |
| 1.4 API | 11 endpoints with exact paths | API contract table |
| 1.5 Money | Whole taka; discount 0–100 with 2 decimals; .5 rounds up | BR-01, BR-02, BR-04 |
| 1.5 Money | Fee change never affects admitted students | FR-AD-04, FR-PG-06, BR-03 |
| 1.5 Money | Due formula; no payment over due (422), even with concurrent cashiers | BR-07, BR-08, FR-PY-03, NFR-01 |
| 1.5 Receipt | 10 digits, branch-identifiable, consecutive, no gaps or duplicates under load and failures | FR-RC-01 to 03, BR-12, NFR-02 |
| 1.5 Reverse | No delete or edit; reverse once, else 409; receipt never reused | FR-PY-06, FR-RV-01 to 04, FR-RC-04, BR-11 |
| 1.5 Collection | Payments by receivedAt day; reversals by reversal day under the original branch; past reports never change | FR-CL-02, FR-CL-03, FR-CL-05, BR-13 |
| 1.5 Time | Dhaka day whatever the server timezone; receivedAt not in the future | BR-09, BR-10, FR-PY-04 |
| 1.5 Concurrency | Block simultaneous payment or reversal on one student; multiple instances | Payment and reversal transactions, NFR-01, NFR-03 |
| 1.5 UI | Everything from the UI; double-click safe; Dhaka times; readable errors | FR-UI-01 to 04, FR-PY-08 |
| 1.6 Bonus | Branch due report by program | FR-DR-01 to 05 |
| 1.6 Bonus | Load test with results in README | FR-LT-01 to 05 |
| 1.7 Deliverables | Repo, README, DECISIONS.md, AI\_USAGE.md, incremental commits | Deliverables checklist |

## Deliverables checklist and open decisions

The repository is judged as it stands at Dec 12, 2026 11:59:59 PM; later commits are ignored. Keep the brief PDF out of the public repo.

**Deliverables**

- [ ] Public GitHub repo with `backend/` and `frontend/` folders
- [ ] Commits made step by step, not one big final commit
- [ ] README.md: prerequisites, env vars, how to run the app, how to run tests, load test results
- [ ] DECISIONS.md: assumptions, trade-offs, what changes in production
- [ ] AI\_USAGE.md (short): which AI tool was used for which part, where it was wrong, and how you caught it
- [ ] Repo link submitted through the submission form before the deadline

**Decisions to record in DECISIONS.md**

| Topic | Ambiguity in the brief | Proposed decision |
| --- | --- | --- |
| Receipt format | "Identifies the branch" but no layout given | 3-digit branch code + 7-digit serial; cap of 999 branches and 9,999,999 receipts per branch |
| Receipt counter | Gap-free under failure | Counter row updated in the payment transaction; no DB sequence or Redis INCR |
| Backdated receivedAt | Allowed but would change a past day's report | Allow up to 1 day back (BR-14); with day close (EX-06), block closed days |
| Course-wise discount | Screens show it per course, but the rule defines only the total | Total by BR-04; per-course split by largest remainder (BR-06) |
| Admission branch | Not stated | Branch selected in the dropdown at admission; used by the due report |
| Payment branch input | No login, so where does branchId come from? | Sent in the request body from the dropdown and validated as an existing branch |
| Reversal branch | Report uses the original branch; who reversed is not specified | Store the reversing branch for audit; count under the original branch |
| Locking | Student-level lock across instances | Postgres SELECT … FOR UPDATE; Redis lock not needed for correctness |
| Redis contents | Left to the candidate | Reference-data cache and idempotency results; never money or serials |
| Mobile format | Not given | Bangladeshi 11-digit 01\[3-9\]XXXXXXXX; normalise +880 |
| Duplicate students | Not given | Same mobile + program allowed with a warning (siblings share phones) |
| Report day | Dhaka time | Day boundaries computed in Asia/Dhaka from UTC timestamps; tested with a non-Dhaka server TZ |
| Production changes | Asked for | Auth and roles, audit log, day close, outbox for SMS, read replica for reports, monitoring |
