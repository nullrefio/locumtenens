#!/usr/bin/env bash
# Convenience wrapper: start the env once (if not already up) and run the suite once, printing
# where the report and failure summary landed. This is the "run and show me" half of the workflow
# — the fix-and-retry half is a human/Claude reading e2e-failures.md, editing code, and calling
# this again (or run-tests.sh alone, once the env is already up — much faster than a full restart).
#
# Usage:
#   loop.sh                 # start env if needed, run full suite
#   loop.sh --full-restart  # stop+start the API/dev-server before running (slow; matches a
#                            # literal "restart everything and retry" each iteration)
#   loop.sh -- <playwright args>   # e.g. loop.sh -- e2e/tests/pipeline.spec.ts
set -uo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

FULL_RESTART=0
if [ "${1:-}" = "--full-restart" ]; then
  FULL_RESTART=1
  shift
fi
if [ "${1:-}" = "--" ]; then shift; fi

if [ "$FULL_RESTART" = 1 ]; then
  "$SCRIPT_DIR/stop-env.sh"
fi
"$SCRIPT_DIR/start-env.sh" || exit $?
"$SCRIPT_DIR/run-tests.sh" "$@"
exit $?
