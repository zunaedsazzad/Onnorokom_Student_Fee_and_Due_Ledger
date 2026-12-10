-- Post-run integrity checks (FR-LT-04, NFR-01, NFR-02). Every "violations" value must be 0.
\pset footer off

\echo '### Receipt series per branch'
SELECT b.code AS branch,
       count(p.id) AS payments,
       coalesce(max(p.serial), 0) AS max_serial,
       coalesce(c.last_serial, 0) AS counter,
       count(DISTINCT p.serial) AS distinct_serials,
       CASE WHEN count(p.id) = coalesce(max(p.serial), 0)
             AND coalesce(max(p.serial), 0) = coalesce(c.last_serial, 0)
             AND count(DISTINCT p.serial) = count(p.id)
            THEN 'gap-free' ELSE 'GAP OR DUPLICATE' END AS result
FROM branches b
LEFT JOIN payments p ON p.branch_id = b.id
LEFT JOIN branch_receipt_counters c ON c.branch_id = b.id
GROUP BY b.code, c.last_serial
ORDER BY b.code;

\echo '### Invariants'
SELECT 'branches with a receipt gap or duplicate' AS "check", count(*) AS violations
FROM (
  SELECT b.id
  FROM branches b
  LEFT JOIN payments p ON p.branch_id = b.id
  LEFT JOIN branch_receipt_counters c ON c.branch_id = b.id
  GROUP BY b.id, c.last_serial
  HAVING count(p.id) <> coalesce(max(p.serial), 0)
      OR coalesce(max(p.serial), 0) <> coalesce(c.last_serial, 0)
      OR count(DISTINCT p.serial) <> count(p.id)
) gaps
UNION ALL
SELECT 'receipt numbers not branch code + serial', count(*)
FROM payments p JOIN branches b ON b.id = p.branch_id
WHERE p.receipt_no <> lpad(b.code::text, 3, '0') || lpad(p.serial::text, 7, '0')
UNION ALL
SELECT 'duplicate receipt numbers', count(*) FROM (
  SELECT receipt_no FROM payments GROUP BY receipt_no HAVING count(*) > 1) d
UNION ALL
SELECT 'students with paid > payable or paid < 0', count(*)
FROM students WHERE paid_amount > total_payable OR paid_amount < 0
UNION ALL
SELECT 'students whose paid_amount differs from payments - reversals', count(*)
FROM students s
WHERE s.paid_amount <>
      coalesce((SELECT sum(amount) FROM payments p WHERE p.student_id = s.id), 0)
    - coalesce((SELECT sum(amount) FROM reversals r WHERE r.student_id = s.id), 0)
UNION ALL
SELECT 'payments with more than one reversal', count(*) FROM (
  SELECT payment_id FROM reversals GROUP BY payment_id HAVING count(*) > 1) r
UNION ALL
SELECT 'idempotency keys used twice', count(*) FROM (
  SELECT idempotency_key FROM payments GROUP BY idempotency_key HAVING count(*) > 1) k;

\echo '### Totals'
SELECT (SELECT count(*) FROM students) AS students,
       (SELECT count(*) FROM payments) AS payments,
       (SELECT count(*) FROM reversals) AS reversals,
       (SELECT sum(paid_amount) FROM students) AS total_paid;
