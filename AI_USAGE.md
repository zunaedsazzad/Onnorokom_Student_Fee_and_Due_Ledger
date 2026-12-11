# AI usage

<!-- Draft written by Claude at the end of each phase. Review and edit it in your own words: this file is your statement. -->

## Tools

- **Claude Code** (model: Claude Opus 5.5) in the Claude desktop app. It was used for scaffolding,
  planning, implementation, tests and documentation drafts.

## How I worked

- I wrote the functional requirements document first. I then prompted the AI one phase at a time
  from [the implementation plan](./docs/IMPLEMENTATION_PLAN.md).
- Every change had to pass the same gates before it was accepted: a build with warnings as errors,
  unit tests, integration tests against real PostgreSQL and Redis, and the frontend
  typecheck/lint/tests/build.
- I reviewed the diffs and decided what was committed.

## Where AI was used, and where it was wrong

| Area | What the AI did | Where it was wrong | How it was caught |
| --- | --- | --- | --- |
| Scaffold | Solution layout, API plumbing (errors, correlation ids, health), frontend shell, Docker setup | Picked EF Core 11 / Npgsql 11 packages, which need .NET 11, for a .NET 10 SDK | Checked package target frameworks before restoring; pinned to 10.x |
| Scaffold | — | Mixed EF Core patch versions (10.0.15 vs 10.0.16) | MSB3277 build warnings; fixed with central transitive pinning |
| Scaffold | — | A Dockerfile `HEALTHCHECK` that would have started a second copy of the API | Self-review before running; removed |
| Scaffold | — | Blamed a hanging `dotnet restore` in Docker on IPv6 | A `curl` test from a container showed that the machine's Docker bridge has no outbound traffic at all; the change was reverted |
| Scaffold | — | Obsolete Testcontainers constructor; a class name that breaks analyzer rule CA1711 | Warnings-as-errors build |
| Scaffold | — | `eslint-disable` comments in an oxlint project (they do nothing) | Lint output still showed the warnings; replaced with oxlint directives |
| Scaffold | — | Npgsql Kerberos (`libgssapi_krb5`) error noise in container logs | Read the container logs during the compose smoke test; disabled GSS in the connection strings |
| Plan | Phased plan, data model, error catalogue, test strategy, this documentation protocol | — | Reviewed by me before starting P0 |
| P0 foundation | Validation filter, DB error translation, Dhaka JSON times, test infrastructure, frontend primitives, CI | Database reset (Respawn) crashed on a schema with no tables yet | First integration test run; reset now waits until tables exist |
| P0 foundation | — | Used the library `FakeTimeProvider`, which cannot move backwards in time | Failing integration test; replaced with a small settable `TestClock` |
| P0 foundation | — | The error body's `traceId` was the internal activity id, not the correlation id the user sees (`TryAdd` lost to the framework default) | Integration test `Unexpected_errors_hide_internals_and_carry_the_correlation_id` |
| P0 foundation | — | Used MSW's old option name `onUnhandledRequest` (renamed to `onUnhandledFrame` in MSW 3), so unmocked requests were only warnings | `tsc` typecheck error; confirmed afterwards with a throwaway test |
| P0 foundation | — | A CI step name containing `:` made the workflow YAML invalid | YAML parse check before committing |
| P1 branches | Branch create/list/get, receipt counter row, cached list, Setup screen form and table | Wrote the case-insensitive duplicate check with `ToLowerInvariant()`, which EF Core cannot translate to SQL, so every create returned 500 | 10 of the new integration tests failed; the server log showed the translation error; switched to `ToLower()` (maps to `lower(name)`, the indexed expression) |
| P2 programs | Programs with courses, fee change with history and row-version concurrency, Setup screen program form and course table | Called `AsSplitQuery()` in the Application layer, which only references EF Core, not its relational package | Build error; dropped it (one program list query is small) |
| P2 programs | — | Screen-reader text for the course row buttons ran together ("Change feefor Physics") | A UI test could not find the button by name; switched to explicit `aria-label`s |
| P3 fee engine | Fee calculator in C# and TypeScript, golden vectors from an independent Python reference, random-input invariant tests | First TypeScript version indexed arrays in a way the strict compiler setting (`noUncheckedIndexedAccess`) rejects | Typecheck errors; rewrote the split around per-course objects |
| P3 fee engine | — | The frontend test read the shared vectors from outside `frontend/`, which would have broken the Docker image build (it type-checks all of `src`, tests included) | Self-review of the Dockerfile before finishing; tests moved to their own tsconfig, then a copy of `frontend/` without `contracts/` was built to prove it |
| P4 admission | Student admission with fee snapshot, duplicate-mobile warning, registration numbers, Admission screen with live preview | Put `.When(...)` after `NotEmpty().BangladeshiMobile()`; FluentValidation applies it to the whole chain, so a missing mobile passed validation | Integration test `Missing_and_empty_fields_are_named`; fixed with `ApplyConditionTo.CurrentValidator` |
| P5 student list and details | Paged search with filters and sorts, ledger endpoint, list page with URL state, details page | Gave the balance `<dl>` an `aria-label` and expected a "list" role; a `<dl>` has no such role, so screen readers would not announce the label | A UI test could not find it by role; wrapped it in a labelled section |
| P0 foundation (found after P5) | — | The API Dockerfile never copied `backend/.editorconfig`, so inside the image the EF migrations were not treated as generated code and analyzer rule CA1861 (warnings are errors) failed the publish from P2's first migration onward; local and CI builds have the file and passed | The CI Docker image job failed; reproduced with `docker compose build`, fixed by copying `.editorconfig` into the build stage |
| P5 student list and details (found after P5) | — | The search test waited for the URL to change and then checked the last request at once; the request goes out a render later, so on a slow CI runner it still saw the page-load request (`page: '3'` instead of `q: 'rah'`). It never failed locally, even on one busy core | Frontend CI job failed on one push; the log showed the assertion; the test now waits for the request itself |
| P6 payments and receipts | Locked payment transaction with gap-free receipts, idempotency with a Redis fast path, receipt endpoint, টাকা নাও form and printable receipt, concurrency tests | Bound the `Idempotency-Key` header as a required `string`, so a missing header would have failed at parameter binding with a generic 400 `BAD_REQUEST`, before the filter that returns `IDEMPOTENCY_KEY_REQUIRED` | Self-review of the endpoint before running tests; made the parameter optional so the filter decides, and `A_missing_or_unusable_idempotency_key_returns_400` now covers it |
| P6 payments and receipts | — | A test expected `"5000"` (a JSON string) to be refused as an amount; ASP.NET Core's web JSON defaults read numbers from strings, as on every other endpoint | The test failed with 201; kept the framework behaviour, recorded it in D-44, and the test now uses `"abc"` |
| P7 reversals | Reversal endpoint with the idempotency check ahead of the 409, one-per-payment index, Reverse button and dialog, concurrency tests | A frontend test's mock server answered a reversal with an empty `{}` body; the success handler read `result.reversal.receiptNo`, threw, and the dialog stayed open, so the test failed for a reason the real API cannot produce | The double-click test failed; the mock now falls through to the realistic 201 body |
| P8 daily collection report | Report endpoint by branch and Dhaka day, reversals under the original branch, CSV with BOM and formula guard, report screen with print and CSV link | Wrote the frontend tests expecting `Friday 11 December 2026` and `-৳ 2,000`; `Intl` in en-GB writes `Friday, 11 December 2026`, and the money formatter put the minus after the taka sign (`৳ -2,000`), which reads badly | The tests failed; fixed the date expectations, and reversals now render as `−৳ 2,000` in red |
| P9 hardening and demo seed | Demo seed through the real handlers, request size limit, API and nginx security headers, browser UI audit, README API table | When asked how to run the project (after P6), I said the API loads demo data in Development. Only the setting existed; nothing used it | Found when starting P9; the seed now exists, and the README says exactly what it creates |
| P9 hardening and demo seed | — | The UI audit found two of my own earlier bugs: negative net cash rendered as `৳ -17,900` (P8), and the P6 "Receipt … issued" line stayed visible after that payment was reversed (P7) | Real-browser audit on seeded data; both fixed, each with a test that fails without the fix |
| P10 branch due report | Due report endpoint (now and as-of), shared date parsing, Due report screen | — | — |
| P11 load test | Two-instance stack behind nginx, k6 with five simultaneous scenarios, SQL integrity checks, 100k-student search timing, one-command runner | The first k6 runs failed on my harness, not the app: `__ITER` does not exist in k6's setup, the k6 container could not write the results folder, and my readiness probe hit nginx before either API listened, so nginx marked both instances down and 17 payments got 502 | Read the k6, nginx and API logs (the API logged no error; the integrity checks were clean even then); fixed the script, ran k6 as the host user, probed each instance directly before load, and let nginx retry a connect failure on the other instance |
| P11 load test | — | My first mobile-search pattern for the 100k check matched no synthetic student, so its timing proved little | Noticed in the plan output (`rows=0`); switched to a pattern that matches thousands and reran |
| Richer demo seed | Two weeks of Udvash/Unmesh history through the real handlers at past clock times | My first version counted planned students, not admitted ones (the test caught it). A seed run at 3 AM left today empty because events only fell between 09:00 and 18:00. And I mixed Bangla first names with English surnames | Counted real admissions; squeezed today's hours into the time already passed; kept each name in one script. Checked with `checks.sql` and the screens on a throwaway stack |
| UI from the design handoff | Every screen restyled to the artboards: one stylesheet, light/dark theme, icons, receipt in words, print layouts, phone card list | Five tests failed on text the design adds (amount in words, total rows, "% collected"), and on phones the sidebar stretched to half the screen on short pages | Checked each failure was new design text and updated only those assertions; found the layout bug by measuring the page on a throwaway stack and fixed the flex wrap |
| UI follow-ups and language switch | Top navbar, branch box top right, coloured Onnorokom receipt, English/বাংলা switch with ~300 translated strings, Bangla amount in words | A missed `button` link style made "Open student details" green on orange; the edit helper I used added duplicate imports in two files | The user spotted the button in a screenshot; typecheck caught the imports; a coverage test now fails if any UI string lacks a Bangla entry. Checked every flow in both languages on a throwaway stack |
| P12 stretch features | Audit log interceptor, payment method and transaction id, branch cashiers, CSV exports, migrations, 21 new tests, demo seed with cashiers and mixed methods | Adding fields to the collection CSV broke one existing exact-match test; new request fields first changed the JSON body of a plain cash payment, which broke two UI tests | I kept the old body and idempotency fingerprint for a plain cash payment, appended CSV columns at the end, and checked each flow on a throwaway stack. The QR package was added only after the user approved it; day close is left as a design |
| Receipt on one page | Print layout pinned to one A5 page, checked by printing to PDF in headless Chrome | My first check measured the receipt at a screen width; a normal receipt still put its footer on page 2, and a 64-character transaction id was cut by the two-line limit | Printing real PDFs and counting pages with `pdfinfo` showed both; ids now get three lines. Later the user still saw two pages: their running web image predated the fix, which I found by reading the CSS it served |
| P13 verification | Fresh-copy walkthrough script, traceability map, open-decision index, hygiene sweep | My walkthrough script read a response field that does not exist (`payable` instead of `totalPayable`) | The script crashed on the first run; fixed the script, not the API |

## Prompt log

1. **10 Dec:** "Follow the md file for the whole project functional requirements and set up the
   project with a production-grade architecture." The result was the scaffold.
2. **10 Dec:** "Generate a detailed plan for implementing the features one by one, including
   updating AI_USAGE and DECISIONS." The result was `docs/IMPLEMENTATION_PLAN.md`.
3. **10 Dec:** "Start P0." The result was the feature foundation: shared backend pipeline, test
   infrastructure, frontend primitives, CI, and the restored README.
4. **10 Dec:** "Start P1." The result was branch setup: `POST/GET /branches`, unique name and code
   with clean 409s, a receipt counter per branch, the cached list, and the Setup screen.
5. **10 Dec:** "Start P2." The result was programs and courses: `POST/GET /programs`,
   `PATCH /courses/{id}` with fee history, safe simultaneous fee changes, and the Setup screen.
6. **10 Dec:** "Start P3." The result was the fee engine: BR-04..06 in C# and TypeScript, bound by
   one shared set of golden vectors.
7. **10 Dec:** "Start P4." The result was admission: `POST /students` with a fee snapshot,
   duplicate-mobile warnings and gap-free registration numbers, and the Admission screen with a
   live fee preview.
8. **10 Dec:** "Start P5." The result was the student list (search by name or mobile, filters,
   sorting and paging, all kept in the URL) and the student details page with the full ledger.
9. **11 Dec:** "There is an issue in CI/docker image. Fix the issue." The result was two fixes:
   the API image now copies `.editorconfig` (its build failed on analyzer rules), and a
   timing-sensitive student-search test now waits for its request.
10. **11 Dec:** "Start P6." The result was payments: `POST /students/{id}/payments` with a student
    row lock, gap-free per-branch receipt numbers, required idempotency keys (replay 200, reuse 422)
    and backdating limits; `GET /payments/{id}`; the টাকা নাও form and the printable A5 receipt;
    and concurrency tests for over-collection, gap-free receipts, duplicate keys and Redis down.
11. **11 Dec:** "Start P7." The result was reversals: `POST /payments/{id}/reversal` with a reason,
    once per payment (409 otherwise, replay 200 with the same key), counted under the original
    branch while the reversing branch is kept for audit; the Reverse button and confirm dialog;
    and tests for the byte-identical payment row, 10 simultaneous reversals and retired receipt
    numbers.
12. **11 Dec:** "Start P8." The result was the daily collection report:
    `GET /branches/{id}/collections?date=` (payments by Dhaka day of receipt, reversals by Dhaka day
    made under the original branch, past days never change), CSV export with a BOM, and the
    দৈনিক collection screen with the date in the URL, print view and CSV download.
13. **11 Dec:** "Start P9." The result was the demo seed (3 branches, 2 programs, 20 students,
    payments over two days and two reversals, all through the real handlers), a 64 KB request limit,
    security headers on the API and the nginx UI, a browser audit of FR-UI-01..06 with two fixes,
    and a README API table.
14. **11 Dec:** "Start P10." The result was the branch due report:
    `GET /branches/{id}/due-report[?asOf=]` by program for students admitted at the branch, with
    payments from any branch, an as-of mode based on received time, and the Due report screen whose
    rows open the filtered student list. No AI mistakes surfaced in this phase; every test passed
    on its first run.
15. **11 Dec:** "Start P11", then "Yes, pull and run" (permission to download the k6 image). The
    result was `loadtest/`: two API instances behind nginx, five simultaneous k6 scenarios, SQL
    integrity checks and a 100k-student search check, with results in the README: 600 payments/min
    at p95 30 ms, no server errors, gap-free receipts and 0 integrity violations.
16. **11 Dec:** "add some dummy data for udvash unmesh coaching in the database for everyfield as
    seed data so that i can start the testing of ui and features". The demo seed became two weeks
    of history across 8 branches and 5 programs, with every case the screens show.
17. **11 Dec:** "now implement the ui as like the pages inside design folder." Every screen now
    follows the design handoff in `designs/`: one plain stylesheet, light and dark themes, a
    grouped sidebar, the A5 receipt with the amount in words, and an A4 print layout for the daily
    collection report. Behaviour, API calls and validation are unchanged.
18. **11–12 Dec:** UI follow-ups: "add a navbar ... a name like Udvash office panel", "replace
    the branch selection section ... to right top side", a fix for the "open student details"
    button colour, "design the invoice/reciept more beautiful ... from Onnorokom Edtech", and "add
    the language option Bangla and english in the navbar". Result: the navbar with panel name,
    theme and language switches; the branch box top right; the green-and-orange Onnorokom Edtech
    receipt; and a full Bangla interface (D-59). Then smaller asks on 12 Dec: show the desk branch
    on the admission form and offer "Add payment" after admitting; a programs list with one
    program card at a time on Setup; square corners everywhere; shorter sidebar items; and aligned
    number columns in the due report.
19. **12 Dec:** "implement P12". Built the stretch items in plan order: audit log (EX-10), payment
    method with transaction id (EX-03), branch cashiers on payments, reversals and receipts
    (EX-02), and CSV export of the student list and due report (EX-12). Then "Yes, add qrcode": the
    receipt prints a QR code of its own page (EX-05). Day close (EX-06) is designed in DECISIONS
    §12 but not built (D-60).
20. **12 Dec:** "the invoice must be in one page. it wont cross the 1 page limit. make sure it".
    The receipt was spilling its footer onto a second page. It now prints in a fixed one-page A5
    box with a compact layout. I checked it by printing worst-case receipts to PDF and counting
    pages with `pdfinfo` (D-58 Printing). The user still got two pages: their running app was an
    older build without the fix. I left 4mm of spare room in the box and checked A4 and Letter
    paper too; rebuilding the web container is theirs to run.
21. **12 Dec:** "start p13 but do not commit or push or checking the public repo". A copy of the
    working tree started on empty volumes passed the seven-step walkthrough; tests, the load test
    re-run, the traceability walk (`docs/TRACEABILITY.md`), the open-decision index in DECISIONS
    and the secrets/TODO sweep were done. Push, tag and submission are left to the user.
