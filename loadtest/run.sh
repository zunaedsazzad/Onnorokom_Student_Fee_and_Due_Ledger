#!/usr/bin/env bash
# One command for the load test (P11): start 2 API instances behind nginx, run k6, check the
# database, time student search at 100k students, write results/<timestamp>.md, tear down.
#   ./run.sh            full run
#   KEEP=1 ./run.sh     leave the stack running afterwards
set -euo pipefail
cd "$(dirname "$0")"

RUN_ID=$(date -u +%Y%m%dT%H%M%SZ)
LB_PORT=${LB_PORT:-18090}
LOADTEST_UID=$(id -u)
LOADTEST_GID=$(id -g)
export LB_PORT LOADTEST_UID LOADTEST_GID
compose() { docker compose -f docker-compose.loadtest.yml "$@"; }
psql_run() { compose exec -T postgres psql -U feeledger -d feeledger -v ON_ERROR_STOP=1 "$@"; }
OUT="results/${RUN_ID}.md"
mkdir -p results

cleanup() { if [[ "${KEEP:-0}" != "1" ]]; then compose --profile k6 down -v --remove-orphans >/dev/null 2>&1 || true; fi; }
trap cleanup EXIT

echo "==> Building and starting postgres, redis, api1, api2, lb"
compose up -d --build postgres redis api1 api2 lb
# Ask each instance directly (from inside the network) before any traffic goes through nginx, so
# the balancer never sees a refused connection at start-up.
for svc in api1 api2; do
  for i in $(seq 1 60); do
    if compose exec -T lb wget -q -O /dev/null "http://${svc}:8080/health"; then break; fi
    sleep 2
    [[ $i == 60 ]] && { echo "$svc did not become healthy"; compose logs "$svc" | tail -50; exit 1; }
  done
done
curl -sf "http://127.0.0.1:${LB_PORT}/health" >/dev/null

echo "==> Running k6"
set +e
compose --profile k6 run --rm -e RUN_ID="$RUN_ID" k6 run --quiet /scripts/payments.js
K6_EXIT=$?
set -e

echo "==> Integrity checks"
psql_run -f - < checks.sql > "results/checks-${RUN_ID}.txt"
cat "results/checks-${RUN_ID}.txt"

echo "==> Requests served per instance"
ip_of() { docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' "$(compose ps -q "$1")"; }
LB_LOG=$(compose logs --no-log-prefix lb 2>/dev/null)
API1=$(grep -c "upstream=$(ip_of api1):8080" <<<"$LB_LOG" || true)
API2=$(grep -c "upstream=$(ip_of api2):8080" <<<"$LB_LOG" || true)
LB_5XX=$(grep -cE '" 5[0-9]{2} upstream=' <<<"$LB_LOG" || true)
echo "api1: ${API1} requests, api2: ${API2} requests, 5xx at the balancer: ${LB_5XX}"

echo "==> Search at 100k students"
psql_run -f - < search-100k.sql > "results/search-${RUN_ID}.txt"
SEARCH_TIMES=""
for q in rahim 'Ayesha%20Kabir' 0170000; do
  curl -s -o /dev/null "http://127.0.0.1:${LB_PORT}/students?q=${q}" # warm up
  t=$(curl -s -o /dev/null -w '%{time_total}' "http://127.0.0.1:${LB_PORT}/students?q=${q}")
  SEARCH_TIMES+="| \`GET /students?q=${q}\` | $(awk -v t="$t" 'BEGIN { printf "%.0f ms", t * 1000 }') |"$'\n'
done

{
  echo "# Load test run ${RUN_ID}"
  echo
  echo "## Machine"
  echo
  echo "- CPU: $(lscpu | sed -n 's/^Model name: *//p') ($(nproc) threads)"
  echo "- Memory: $(free -g | awk '/^Mem:/ { print $2 " GB" }')"
  echo "- OS: $(uname -sr); $(docker --version)"
  echo "- Everything (2 API instances, nginx, PostgreSQL, Redis, k6) on this one machine in Docker."
  echo
  echo "## Instances"
  echo
  echo "- 2 API instances behind nginx round-robin. Requests served: api1 ${API1}, api2 ${API2}; 5xx at the balancer: ${LB_5XX}."
  echo
  cat "results/k6-${RUN_ID}.md"
  echo
  echo "k6 exit code: ${K6_EXIT} (0 = every threshold passed)"
  echo
  echo "## Integrity checks (checks.sql)"
  echo
  echo '```'
  cat "results/checks-${RUN_ID}.txt"
  echo '```'
  echo
  echo "## Student search at 100k students (NFR-06)"
  echo
  echo "| Request (through the load balancer) | Time |"
  echo "| --- | ---: |"
  printf '%s' "$SEARCH_TIMES"
  echo
  echo '```'
  cat "results/search-${RUN_ID}.txt"
  echo '```'
} > "$OUT"

echo "==> Wrote $OUT"
exit "$K6_EXIT"
