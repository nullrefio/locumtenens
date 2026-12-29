#!/usr/bin/env bash
# Starts the real WebsiteApi (:6244) and the Vite dev server (:5684) in the background and waits
# for both to answer. Leaves them running (PIDs + logs in e2e/scripts/.state/) for run-tests.sh to
# hit repeatedly — restarting a .NET API + Vite for every test iteration is slow, so this is a
# separate step from run-tests.sh on purpose. Assumes the database is already migrated (and seeded
# if you need real data) — see setup-db.sh.
set -euo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

require_cmd dotnet
require_cmd npm

if curl -sf -o /dev/null "$API_HEALTH_URL" 2>/dev/null; then
  log "API already running at $API_URL — leaving it alone"
else
  log "starting WebsiteApi..."
  (cd "$SRC_DIR" && nohup dotnet run --project Nullref.LocumTenens.WebsiteApi >"$API_LOG" 2>&1 &
   echo $! > "$API_PID_FILE")
  wait_for_url "$API_HEALTH_URL" "WebsiteApi" 120
fi

if curl -sf -o /dev/null "$WEB_URL" 2>/dev/null; then
  log "dev server already running at $WEB_URL — leaving it alone"
else
  log "starting Vite dev server..."
  (cd "$WEBSITE_DIR" && nohup npm run dev >"$DEV_LOG" 2>&1 &
   echo $! > "$DEV_PID_FILE")
  wait_for_url "$WEB_URL" "Vite dev server" 60
fi

if [ ! -f "$STATE_DIR/chromium-installed" ]; then
  log "installing the Playwright chromium build (one-time)..."
  (cd "$WEBSITE_DIR" && npm run test:e2e:install)
  touch "$STATE_DIR/chromium-installed"
fi

log "environment ready: API=$API_URL  WEB=$WEB_URL"
log "logs: $API_LOG  $DEV_LOG"
