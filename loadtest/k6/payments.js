// Load test for payments and reversals (P11, FR-LT-01..03, NFR-01..04).
// Runs inside the grafana/k6 container on the load test network: see ../run.sh.
//
// Five scenarios run at the same time against two API instances behind a load balancer:
//   throughput  10 payments/s for 3 minutes across 3 branches and 300 students (NFR-04)
//   hot         50 VUs paying one student until the due is used up (NFR-01)
//   failures    ~20% of traffic: over-due, 1500.5, future receivedAt, unknown student (FR-LT-02)
//   duplicates  the same Idempotency-Key sent 5x at once (FR-LT-03)
//   reversals   10 reversals of one payment at once (FR-LT-03)
import http from 'k6/http'
import { check } from 'k6'
import exec from 'k6/execution'
import { Counter } from 'k6/metrics'

const BASE = __ENV.BASE_URL || 'http://lb'
const STUDENTS = 300
const HOT_PAYABLE = 15000
const HOT_AMOUNT = 500 // exactly 30 payments fit
const PAYMENT_AMOUNT = 100

// 4xx answers are expected in this test; only 5xx and network errors count as failed requests.
http.setResponseCallback(http.expectedStatuses({ min: 200, max: 499 }))

const OUTCOMES = [
  'payment 201',
  'payment 200 replay',
  'reversal 201',
  'VALIDATION_FAILED',
  'AMOUNT_EXCEEDS_DUE',
  'RECEIVED_AT_IN_FUTURE',
  'STUDENT_NOT_FOUND',
  'PAYMENT_ALREADY_REVERSED',
  'other',
]
const outcomes = new Counter('outcomes')
const SCENARIOS = ['throughput', 'hot', 'failures', 'duplicates', 'reversals']

export const options = {
  setupTimeout: '5m',
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
  scenarios: {
    throughput: {
      executor: 'constant-arrival-rate',
      exec: 'pay',
      rate: 10,
      timeUnit: '1s',
      duration: '3m',
      preAllocatedVUs: 40,
      maxVUs: 150,
    },
    hot: {
      executor: 'shared-iterations',
      exec: 'hot',
      vus: 50,
      iterations: 200,
      startTime: '30s',
      maxDuration: '2m',
    },
    failures: {
      executor: 'constant-arrival-rate',
      exec: 'fail',
      rate: 5,
      timeUnit: '2s', // 2.5/s, 20% of the 12.5/s total
      duration: '3m',
      preAllocatedVUs: 10,
      maxVUs: 50,
    },
    duplicates: {
      executor: 'per-vu-iterations',
      exec: 'duplicates',
      vus: 5,
      iterations: 6,
      startTime: '20s',
      maxDuration: '2m',
    },
    reversals: {
      executor: 'per-vu-iterations',
      exec: 'reversals',
      vus: 3,
      iterations: 7,
      startTime: '40s',
      maxDuration: '2m',
    },
  },
  thresholds: {
    'http_req_duration{scenario:throughput}': ['p(95)<300'], // NFR-04
    'http_req_failed{scenario:throughput}': ['rate==0'],
    http_req_failed: ['rate==0'], // no 5xx anywhere
    checks: ['rate==1'],
    // Sub-metrics so the summary shows latency per scenario and a count per outcome.
    'http_req_duration{scenario:hot}': ['max>=0'],
    'http_req_duration{scenario:failures}': ['max>=0'],
    'http_req_duration{scenario:duplicates}': ['max>=0'],
    'http_req_duration{scenario:reversals}': ['max>=0'],
    ...Object.fromEntries(OUTCOMES.map((o) => [`outcomes{outcome:${o}}`, ['count>=0']])),
    ...Object.fromEntries(SCENARIOS.map((sc) => [`http_reqs{scenario:${sc}}`, ['count>=0']])),
  },
}

let seq = 0
// Unique per request; __VU is 0 during setup, and setup has no iteration number.
const key = (prefix) =>
  `${prefix}-${__VU}-${seq++}-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`

const json = (body) => JSON.stringify(body)
const headers = (idempotencyKey) => ({
  'Content-Type': 'application/json',
  'Idempotency-Key': idempotencyKey,
})

function post(path, body, idempotencyKey, name) {
  return http.post(`${BASE}${path}`, json(body), { headers: headers(idempotencyKey), tags: { name } })
}

function record(kind, res) {
  let outcome = 'other'
  if (res.status === 201) outcome = `${kind} 201`
  else if (res.status === 200 && kind === 'payment') outcome = 'payment 200 replay'
  else if (res.status >= 400 && res.status < 500) {
    const code = res.json('code')
    outcome = OUTCOMES.includes(code) ? code : 'other'
  }
  outcomes.add(1, { outcome })
  return outcome
}

function must(res, status, what) {
  if (res.status !== status) {
    throw new Error(`setup: ${what} returned ${res.status}: ${res.body}`)
  }
  return res.json()
}

export function setup() {
  const branches = [
    ['Load Farmgate', '101'],
    ['Load Mirpur', '102'],
    ['Load Chattogram', '103'],
  ].map(([name, code]) => must(post('/branches', { name, code }, key('b'), 'setup'), 201, 'branch'))

  const program = must(
    post(
      '/programs',
      {
        name: 'Load test program',
        courses: [
          { name: 'Physics', fee: 50000 },
          { name: 'Chemistry', fee: 50000 },
        ],
      },
      key('p'),
      'setup',
    ),
    201,
    'program',
  )
  const hotProgram = must(
    post('/programs', { name: 'Hot program', courses: [{ name: 'Model test', fee: HOT_PAYABLE }] }, key('p'), 'setup'),
    201,
    'hot program',
  )

  const admit = (i, prog, branch) =>
    must(
      post(
        '/students',
        {
          name: `Load Student ${i}`,
          mobile: `017${String(10000000 + i).slice(-8)}`,
          programId: prog.id,
          courseIds: prog.courses.map((c) => c.id),
          discountPercent: 0,
          branchId: branch.id,
        },
        key('s'),
        'setup',
      ),
      201,
      `student ${i}`,
    ).student

  const students = []
  for (let i = 0; i < STUDENTS; i++) {
    const branch = branches[i % branches.length]
    students.push({ id: admit(i, program, branch).id, branchId: branch.id })
  }
  const hot = admit(STUDENTS, hotProgram, branches[0])

  return { branches: branches.map((b) => b.id), students, hotId: hot.id }
}

const pick = (list) => list[Math.floor(Math.random() * list.length)]

/** throughput: a valid payment for a random student, taken at a random branch. */
export function pay(data) {
  const student = pick(data.students)
  const res = post(
    `/students/${student.id}/payments`,
    { amount: PAYMENT_AMOUNT, branchId: pick(data.branches) },
    key('pay'),
    'pay',
  )
  record('payment', res)
  check(res, { 'throughput: payment 201': (r) => r.status === 201 })
}

/** hot: everyone pays the same student; once the due is used up the answer must be 422. */
export function hot(data) {
  const res = post(
    `/students/${data.hotId}/payments`,
    { amount: HOT_AMOUNT, branchId: pick(data.branches) },
    key('hot'),
    'hot',
  )
  const outcome = record('payment', res)
  check(res, {
    'hot: 201 or AMOUNT_EXCEEDS_DUE': () => outcome === 'payment 201' || outcome === 'AMOUNT_EXCEEDS_DUE',
  })
}

/** failures: requests that must be refused without using a receipt number. */
export function fail(data) {
  const student = pick(data.students)
  const branchId = pick(data.branches)
  const cases = [
    ['AMOUNT_EXCEEDS_DUE', student.id, { amount: 200000, branchId }],
    ['VALIDATION_FAILED', student.id, { amount: 1500.5, branchId }],
    [
      'RECEIVED_AT_IN_FUTURE',
      student.id,
      { amount: 100, branchId, receivedAt: new Date(Date.now() + 3600 * 1000).toISOString() },
    ],
    ['STUDENT_NOT_FOUND', '00000000-0000-0000-0000-000000000001', { amount: 100, branchId }],
  ]
  const [expected, studentId, body] = pick(cases)
  const res = post(`/students/${studentId}/payments`, body, key('fail'), 'fail')
  const outcome = record('payment', res)
  check(res, { [`failures: ${expected}`]: () => outcome === expected })
}

/** duplicates: one payload, one key, five copies at once: one 201, the rest replays. */
export function duplicates(data) {
  const student = pick(data.students)
  const idempotencyKey = key('dup')
  const body = json({ amount: PAYMENT_AMOUNT, branchId: pick(data.branches) })
  const request = {
    method: 'POST',
    url: `${BASE}/students/${student.id}/payments`,
    body,
    params: { headers: headers(idempotencyKey), tags: { name: 'duplicates' } },
  }
  const responses = http.batch([request, request, request, request, request])
  const results = responses.map((r) => record('payment', r))
  const receipts = new Set(responses.filter((r) => r.status < 300).map((r) => r.json('receiptNo')))
  check(results, {
    'duplicates: exactly one 201, four 200 replays': (o) =>
      o.filter((x) => x === 'payment 201').length === 1 &&
      o.filter((x) => x === 'payment 200 replay').length === 4,
    'duplicates: all five carry the same receipt': () => receipts.size === 1,
  })
}

/** reversals: ten different reversal requests for one payment at once: one 201, nine 409. */
export function reversals(data) {
  const student = pick(data.students)
  const branchId = pick(data.branches)
  const paid = post(
    `/students/${student.id}/payments`,
    { amount: PAYMENT_AMOUNT, branchId },
    key('rp'),
    'reversals',
  )
  record('payment', paid)
  if (!check(paid, { 'reversals: payment to reverse 201': (r) => r.status === 201 })) return

  const paymentId = paid.json('payment.id')
  const requests = Array.from({ length: 10 }, (_, i) => ({
    method: 'POST',
    url: `${BASE}/payments/${paymentId}/reversal`,
    body: json({ reason: `Load test reversal ${i}`, branchId: pick(data.branches) }),
    params: { headers: headers(key('rev')), tags: { name: 'reversals' } },
  }))
  const results = http.batch(requests).map((r) => record('reversal', r))
  check(results, {
    'reversals: exactly one 201, nine PAYMENT_ALREADY_REVERSED': (o) =>
      o.filter((x) => x === 'reversal 201').length === 1 &&
      o.filter((x) => x === 'PAYMENT_ALREADY_REVERSED').length === 9,
  })
}

/** hot student: after the run, paid must equal payable exactly (NFR-01). */
export function teardown(data) {
  const res = http.get(`${BASE}/students/${data.hotId}`, { tags: { name: 'teardown' } })
  const student = res.json('student')
  check(student, {
    'hot: paid equals payable exactly': (s) => s.paidAmount === HOT_PAYABLE && s.due === 0,
  })
}

const ms = (v) => (v === undefined ? '–' : `${v.toFixed(1)} ms`)

export function handleSummary(data) {
  const m = data.metrics
  const lines = []
  lines.push('### k6 summary', '')
  lines.push(`- Total HTTP requests: ${m.http_reqs.values.count} (${m.http_reqs.values.rate.toFixed(1)}/s over the run, setup included)`)
  lines.push(`- Failed requests (5xx or network): ${(m.http_req_failed.values.rate * 100).toFixed(2)}%`)
  lines.push(`- Checks passed: ${m.checks.values.passes} / ${m.checks.values.passes + m.checks.values.fails}`, '')
  lines.push('| Scenario | Requests | p50 | p90 | p95 | p99 | max |', '| --- | ---: | ---: | ---: | ---: | ---: | ---: |')
  for (const s of SCENARIOS) {
    const d = m[`http_req_duration{scenario:${s}}`]
    if (!d) continue
    const v = d.values
    const requests = m[`http_reqs{scenario:${s}}`]?.values.count ?? '–'
    lines.push(`| ${s} | ${requests} | ${ms(v.med)} | ${ms(v['p(90)'])} | ${ms(v['p(95)'])} | ${ms(v['p(99)'])} | ${ms(v.max)} |`)
  }
  lines.push('', '| Outcome | Count |', '| --- | ---: |')
  for (const o of OUTCOMES) {
    const c = m[`outcomes{outcome:${o}}`]
    lines.push(`| ${o} | ${c ? c.values.count : 0} |`)
  }
  lines.push('', '| Threshold | Result |', '| --- | --- |')
  for (const [name, metric] of Object.entries(m)) {
    for (const [expr, t] of Object.entries(metric.thresholds ?? {})) {
      if (expr.endsWith('>=0')) continue
      lines.push(`| \`${name}\` ${expr} | ${t.ok ? 'pass' : '**FAIL**'} |`)
    }
  }
  lines.push('', '| Check | Passed | Failed |', '| --- | ---: | ---: |')
  const walk = (group) => {
    for (const c of group.checks) lines.push(`| ${c.name} | ${c.passes} | ${c.fails} |`)
    for (const g of group.groups) walk(g)
  }
  walk(data.root_group)

  const stamp = __ENV.RUN_ID || 'latest'
  return {
    stdout: lines.join('\n') + '\n',
    [`/results/k6-${stamp}.md`]: lines.join('\n') + '\n',
    [`/results/k6-${stamp}.json`]: JSON.stringify(data, null, 2),
  }
}
