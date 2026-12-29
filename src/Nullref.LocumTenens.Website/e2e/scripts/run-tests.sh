#!/usr/bin/env bash
# Runs the Playwright suite against an already-running env (see start-env.sh) and writes a short
# failure summary to e2e/scripts/.state/e2e-failures.md, so a fix-and-retry loop can read a
# compact list instead of opening the HTML report every iteration. Any extra args are passed
# straight through to `playwright test` (e.g. a single spec file or -g "some test name").
set -uo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

curl -sf -o /dev/null "$API_URL" 2>/dev/null || curl -sf -o /dev/null "$API_HEALTH_URL" 2>/dev/null || {
  die "API not reachable at $API_URL — run start-env.sh first"
}
curl -sf -o /dev/null "$WEB_URL" 2>/dev/null || die "dev server not reachable at $WEB_URL — run start-env.sh first"

cd "$WEBSITE_DIR"
RESULTS_JSON="$STATE_DIR/e2e-results.json"
rm -f "$RESULTS_JSON"

PLAYWRIGHT_JSON_OUTPUT_NAME="$RESULTS_JSON" npx playwright test --reporter=list,html,json "$@"
STATUS=$?

node "$SCRIPT_DIR/summarize-results.mjs" "$RESULTS_JSON" "$STATE_DIR/e2e-failures.md"

echo
log "full HTML report: (cd \"$WEBSITE_DIR\" && npm run test:e2e:report)"
log "failure summary:  $STATE_DIR/e2e-failures.md"

exit $STATUS
