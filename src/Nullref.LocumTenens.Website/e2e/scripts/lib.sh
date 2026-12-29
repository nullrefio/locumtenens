# Shared config/helpers for the e2e/scripts/* runbook.
# Sourced by the other scripts — not meant to be run directly.

# Resolve src/ (two levels up from this file: e2e/scripts -> e2e -> Website -> src)
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC_DIR="$(cd "$SCRIPT_DIR/../../.." && pwd)"
WEBSITE_DIR="$SRC_DIR/Nullref.LocumTenens.Website"
STATE_DIR="$SCRIPT_DIR/.state"
mkdir -p "$STATE_DIR"

API_URL="http://localhost:6244"
API_HEALTH_URL="$API_URL/api/swagger/v1/swagger.json"
WEB_URL="http://localhost:5684"

API_PID_FILE="$STATE_DIR/api.pid"
DEV_PID_FILE="$STATE_DIR/dev.pid"
API_LOG="$STATE_DIR/api.log"
DEV_LOG="$STATE_DIR/dev.log"

log() { echo "[e2e-loop] $*"; }
die() { echo "[e2e-loop] ERROR: $*" >&2; exit 1; }

wait_for_url() {
  # wait_for_url <url> <label> <timeout_seconds>
  local url="$1" label="$2" timeout="${3:-90}" waited=0
  log "waiting for $label at $url (timeout ${timeout}s)..."
  until curl -sf -o /dev/null "$url"; do
    sleep 2
    waited=$((waited + 2))
    if [ "$waited" -ge "$timeout" ]; then
      die "$label did not come up within ${timeout}s — check its log."
    fi
  done
  log "$label is up (${waited}s)"
}

require_cmd() {
  command -v "$1" >/dev/null 2>&1 || die "'$1' is not on PATH. Install it and re-run."
}
