#!/bin/sh
# Usage: ./dev.sh
# Starts the API (Kestrel, http://localhost:5286) and the Vite dev server
# (http://localhost:5173, proxies /api to :5286). Ctrl-C stops both.
# Env vars (e.g. BENCHCOLLECT_DB) are inherited. dotnet run rebuilds and
# may rewrite repo-root openapi.json — expected, byte-identical.
set -eu

root="$(git rev-parse --show-toplevel)"
cd "$root"

command -v dotnet >/dev/null 2>&1 \
  || { echo "dev.sh: 'dotnet' not on PATH (.NET SDK 10.0.301 per global.json)" >&2; exit 1; }
command -v npm >/dev/null 2>&1 \
  || { echo "dev.sh: 'npm' not on PATH (node >=22.18 required)" >&2; exit 1; }
command -v curl >/dev/null 2>&1 \
  || { echo "dev.sh: 'curl' not on PATH (needed for the backend health wait)" >&2; exit 1; }
[ -d web/node_modules ] \
  || { echo "dev.sh: web/node_modules missing — run: (cd web && npm ci)" >&2; exit 1; }

api_pid=""
vite_pid=""

cleanup() {
  status=$?
  trap - INT TERM EXIT          # no re-entry; children already got terminal SIGINT
  [ -n "$api_pid"  ] && kill "$api_pid"  2>/dev/null || :
  [ -n "$vite_pid" ] && kill "$vite_pid" 2>/dev/null || :
  wait 2>/dev/null || :
  exit "$status"
}
trap cleanup INT TERM EXIT

dotnet run --project src/BenchCollect.Api &
api_pid=$!

# Bounded wait (120 x 1s) for backend health; fail fast if dotnet already died
# (a non-interactive sh reaps dead background jobs, so kill -0 fails once it's gone).
i=0
until curl -fsS http://localhost:5286/api/health >/dev/null 2>&1; do
  kill -0 "$api_pid" 2>/dev/null \
    || { echo "dev.sh: backend exited before becoming healthy" >&2; exit 1; }
  i=$((i + 1))
  [ "$i" -lt 120 ] \
    || { echo "dev.sh: backend not healthy at http://localhost:5286/api/health after 120s — first run does a cold NuGet restore + build (slow), or port 5286 is already in use" >&2; exit 1; }
  sleep 1
done
echo "dev.sh: backend healthy: http://localhost:5286/api/health"

(cd web && exec npm run dev) &   # exec ⇒ $! IS npm/vite, not a subshell
vite_pid=$!

wait    # blocks until both exit; Ctrl-C interrupts, trap cleans up
