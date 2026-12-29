#!/usr/bin/env bash
# Kills the API/dev-server processes started by start-env.sh.
set -uo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

for pf in "$API_PID_FILE" "$DEV_PID_FILE"; do
  if [ -f "$pf" ]; then
    pid="$(cat "$pf")"
    if kill -0 "$pid" 2>/dev/null; then
      kill "$pid" 2>/dev/null
      log "stopped pid $pid ($(basename "$pf"))"
    fi
    rm -f "$pf"
  fi
done
log "stopped"
