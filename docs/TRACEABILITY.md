# Traceability: brief → evidence

Each row of the traceability matrix in the requirements document, with the evidence for it: the
tests that prove it (`File.Test_name`) or the screen that shows it. Backend test files are under
`backend/tests/`, frontend tests sit next to their feature in `frontend/src/`. Walked in P13
against a fresh copy started on empty volumes.

| Brief item | Evidence |
| --- | --- |
| **1.2** .NET 8+, PostgreSQL, Redis, React 18+ | .NET 10, PostgreSQL 17, Redis 7, React 19 (README "Stack"). `HealthEndpointTests.Health_reports_postgres_and_redis_healthy` |
| **1.2** Backend on :8080; DB, Redis and API URL from env | `backend/Dockerfile` (`ASPNETCORE_URLS=http://+:8080`), `docker-compose.yml` (`ConnectionStrings__Postgres`, `ConnectionStrings__Redis`), `VITE_API_BASE_URL` in `.env.example` and `frontend/.env.example`; README "Configuration" |
| **1.3** No login; branch dropdown; payments under that branch | Branch box top right on every screen. `RequireBranch.test` (both); `Payment.test` "asks for a branch before taking money"; `PaymentTests.A_payment_at_another_branch_belongs_to_that_branch_and_its_receipt_series` |
| **1.3** Setup: branch, program with courses, change course fee | Screen `/setup`. `BranchTests.Create_returns_201_with_location_and_zero_padded_code`, `ProgramTests.Create_returns_the_program_with_courses_in_entry_order`, `ProgramTests.Fee_change_updates_the_course_and_records_history`; `BranchSetup.test`, `ProgramSetup.test` "creates a program with several courses in one request", "changes a fee inline, refreshes the list and shows the history" |
| **1.3** Admission: name, mobile, program, courses, discount; course-wise fee, discount, payable | Screen `/admission`. `AdmissionTests.Admission_returns_the_course_wise_breakdown`, `AdmissionTests.Admission_through_the_api_matches_the_shared_fee_vectors`; `Admission.test` "ticks every course of the chosen program and previews the fees live", "admits with the selected branch and shows the saved breakdown" |
| **1.3** Student list: program, payable, paid, due; search by name or mobile | Screen `/students`. `StudentListTests.Lists_every_student_with_program_payable_paid_and_due`, `Name_search_is_partial_and_case_insensitive`, `Digit_search_is_a_partial_mobile_match`; `StudentList.test` (all) |
| **1.3** Student details: ledger, payments, reversals, payment form with optional time, reverse with reason | Screen `/students/{id}`. `PaymentTests.The_ledger_lists_payments_newest_first`; `StudentLedger.test` "lists payments with their status and reversals with reason and branch"; `Payment.test` "sends the received time as Dhaka time and refuses a future one"; `Reversal.test` (all) |
| **1.3** Daily collection report by branch and date | Screen `/collections`. `CollectionReportTests.A_day_with_payments_and_reversals_shows_rows_and_totals`, `No_date_means_today_in_Dhaka`; `CollectionReport.test` (all) |
| **1.4** 11 endpoints with exact paths | README "API at a glance". Every path is exercised by the integration tests above and by the P13 walkthrough |
| **1.5** Whole taka; discount 0–100 with 2 decimals; .5 rounds up | `FeeCalculatorTests.Matches_the_shared_vector`, `The_vector_file_covers_the_requirements_examples`, `Invariants_hold_for_random_inputs`; `RuleBuilderExtensionsTests.WholeTaka`, `MaxTwoDecimals`; `fees.test` (same vector file); `Admission.test` "previews BR-04 rounding exactly like the server: 583 at 15% is 87" |
| **1.5** Fee change never affects admitted students | `AdmissionTests.A_later_fee_change_does_not_change_an_admitted_student`; `StudentTests.Later_fee_changes_do_not_touch_the_snapshot` |
| **1.5** Due formula; no payment over due (422), even with concurrent cashiers | `PaymentTests.An_amount_above_the_due_returns_422_stating_the_due_and_uses_no_receipt_number`, `A_student_with_nothing_due_cannot_pay`; `PaymentConcurrencyTests.Fifty_simultaneous_payments_never_collect_more_than_the_payable`; load test "50 cashiers paying one student at once" + `loadtest/checks.sql` |
| **1.5** Receipt: 10 digits, identifies the branch, consecutive, no gaps or duplicates under load and failures | `Domain/PaymentTests.Receipt_number_is_branch_code_and_7_digit_serial`; `PaymentConcurrencyTests.Receipts_stay_gap_free_when_failing_and_successful_payments_interleave`; `PaymentTests.A_full_receipt_series_returns_422_and_takes_no_money`; load test gap/duplicate checks in `checks.sql` |
| **1.5** Reverse: no delete or edit; once, else 409; receipt never reused | `ReversalTests.A_second_reversal_returns_409`, `Ten_simultaneous_reversals_reverse_once`, `The_payment_row_is_byte_identical_after_the_reversal`, `A_reversed_receipt_number_is_never_issued_again`, `Reversals_cannot_be_edited_or_deleted`; `PaymentTests.Payments_cannot_be_edited_or_deleted` |
| **1.5** Collection: payments by receivedAt day; reversals by reversal day under the original branch; past reports never change | `CollectionReportTests.Payments_at_23_59_59_and_00_00_00_Dhaka_land_on_their_own_days`, `A_later_reversal_at_another_branch_counts_today_under_the_original_branch_and_leaves_yesterday_alone` |
| **1.5** Dhaka day whatever the server timezone; receivedAt not in the future | `DhakaTimeTests` (all); `PaymentTests.A_received_time_in_the_future_returns_400_but_now_is_fine`, `Backdating_allows_yesterday_from_midnight_dhaka_but_not_the_day_before`; `JsonTimeTests.Timestamps_are_written_in_Dhaka_offset`. Tests run with a UTC local zone (`TestClock`); the Docker and load-test APIs run with `TZ=America/New_York` |
| **1.5** Block simultaneous payment or reversal on one student; multiple instances | `PaymentConcurrencyTests` (all); `ReversalTests.Payments_and_reversals_at_the_same_moment_keep_the_balance_exact`; load test on 2 API instances behind nginx (README "Load test results") |
| **1.5** Everything from the UI; double-click safe; Dhaka times; readable errors | `Payment.test` "sends one payment for a fast double-click"; `Reversal.test` "locks while saving, so a double-click reverses once"; `useApiMutation.test`; `time.test`, `dhakaInput.test`, `Receipt.test` "… branch and Dhaka time"; `httpClient.test` (problem+json and network errors); `Payment.test` "shows the server’s over-due message next to the amount" |
| **1.6** Bonus: branch due report by program | Screen `/due-report`. `DueReportTests` (all); `DueReport.test` (all) |
| **1.6** Bonus: load test with results in README | `loadtest/run.sh`; README "Load test results"; reports in `loadtest/results/` |
| **1.7** Repo, README, DECISIONS, AI_USAGE, incremental commits | `README.md`, `DECISIONS.md`, `AI_USAGE.md`; one commit per phase in `git log` |
| Stretch (P12) | `StretchFeatureTests` (all), `AuditLog.test`, `Payment.test` (method, cashier), `Receipt.test` (method, cashier, QR); DECISIONS D-60 |

## P13 walkthrough (fresh copy, empty volumes)

The working tree, without git-ignored files and with no `.env`, was copied to an empty folder and
started with `docker compose` on new volumes. Migrations ran and the demo data was seeded. Then,
through the API:

| Step | Result |
| --- | --- |
| 1. Create a branch | 201 |
| 2. Create a program (two courses) | 201 |
| 3. Admit a student at 10% discount | 201, payable ৳7,200 |
| 4. Pay: the same key sent 5 times at once (double-click) | one payment (one 201, four 200 replays) |
| 4. Pay more than the due | 422 `AMOUNT_EXCEEDS_DUE` |
| 4. Pay without `Idempotency-Key` | 400 `IDEMPOTENCY_KEY_REQUIRED` |
| 5. Reverse; reverse again | 201; 409 `PAYMENT_ALREADY_REVERSED`; due restored |
| 6. Collection report today / yesterday | today: 2 payments, 1 reversal, net ৳1,500; yesterday: empty for the new branch, seeded history for Farmgate |
| 7. Due report | 200, the student's ৳5,700 due listed |

The same student and figures then showed in the UI (student list), with no console errors.
