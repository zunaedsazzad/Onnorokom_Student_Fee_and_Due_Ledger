-- NFR-06: student search at 100k students. Adds synthetic students (straight SQL: the point is
-- the index, not the admission rules), then shows the plan of the list query the API runs for
-- ?q=rahim (a name search), which must use the trigram index.
\pset footer off
\timing off

INSERT INTO students (id, registration_no, name, mobile, program_id, admission_branch_id,
                      discount_percent, total_fee, total_discount, total_payable, paid_amount, admitted_at)
SELECT gen_random_uuid(),
       lpad((9000000000 + g)::text, 10, '0'),
       (ARRAY['Rahim','Karim','Nusrat','Farhana','Sabbir','Ayesha','Tanvir','Imran','Sharmin','Arif'])[1 + g % 10]
         || ' ' || (ARRAY['Uddin','Ahmed','Jahan','Akter','Hossain','Siddiqua','Alam','Kabir','Sultana','Chowdhury'])[1 + (g / 10) % 10]
         || ' ' || g,
       '01' || (3 + g % 7)::text || lpad((g % 100000000)::text, 8, '0'),
       (SELECT id FROM programs ORDER BY created_at LIMIT 1),
       (SELECT id FROM branches ORDER BY code LIMIT 1 OFFSET (g % 3)),
       0, 100000, 0, 100000, 0, now() - (g || ' minutes')::interval
FROM generate_series(1, 100000) AS g;

ANALYZE students;

\echo '### Students now'
SELECT count(*) AS students FROM students;

\echo '### Plan for the name search (q=rahim), first page of 20'
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT s.id, s.registration_no, s.name, s.mobile, s.program_id, p.name, s.admission_branch_id, b.name,
       s.total_payable, s.paid_amount, s.due, s.admitted_at
FROM students s
JOIN programs p ON p.id = s.program_id
JOIN branches b ON b.id = s.admission_branch_id
WHERE lower(s.name) LIKE '%rahim%'
ORDER BY s.name, s.id
LIMIT 20;

\echo '### Plan for the matching count'
EXPLAIN (ANALYZE, COSTS OFF)
SELECT count(*) FROM students s WHERE lower(s.name) LIKE '%rahim%';

\echo '### Plan for a mobile search (q=0170000)'
EXPLAIN (ANALYZE, COSTS OFF)
SELECT count(*) FROM students s WHERE s.mobile LIKE '%0170000%';
