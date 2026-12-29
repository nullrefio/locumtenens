#!/usr/bin/env bash
# One-time (or occasional) database bootstrap for the e2e suite.
#
# The schema is a single, current `InitialCreate` migration (src/Nullref.LocumTenens.DataStorage.
# Migrations/Migrations/20260923223248_InitialCreate.cs) covering all 43 tables including the
# hiring-workflow/geocoding/news/clinician-document work — the older "migration is missing, on
# purpose" note in that project's AGENTS.md is stale as of 2026-09-18 and should be corrected
# there. Nothing to generate before running this.
#
# Usage:
#   setup-db.sh --migrate            # apply schema + calc_distance function (idempotent, safe)
#   setup-db.sh --seed               # ALSO purge and reseed demo data (destructive, asks to confirm)
#   setup-db.sh --migrate --seed
#
set -euo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib.sh"

DO_MIGRATE=0
DO_SEED=0
ASSUME_YES=0
for arg in "$@"; do
  case "$arg" in
    --migrate) DO_MIGRATE=1 ;;
    --seed) DO_SEED=1 ;;
    --yes) ASSUME_YES=1 ;;
    *) die "unknown argument: $arg" ;;
  esac
done
[ "$DO_MIGRATE" = 1 ] || [ "$DO_SEED" = 1 ] || die "pass --migrate and/or --seed"

require_cmd dotnet

if [ "$DO_MIGRATE" = 1 ]; then
  log "applying migrations + public.calc_distance via the migration runner (Nullref.LocumTenens.DataStorage.Migrations)"
  log "NOT using 'dotnet ef database update' alone — it would skip calc_distance (see that project's AGENTS.md)"
  (cd "$SRC_DIR" && dotnet run --project Nullref.LocumTenens.DataStorage.Migrations)
  log "schema + calc_distance applied"
fi

if [ "$DO_SEED" = 1 ]; then
  echo
  echo "!! Nullref.LocumTenens.MockData.TestHarness PURGES demo data before reseeding (MockData:PurgeData=true by default)."
  echo "!! Check ConnectionStrings:Default in Nullref.LocumTenens.MockData.TestHarness/appsettings*.json — this will wipe whatever database it points at."
  if [ "$ASSUME_YES" != 1 ]; then
    read -r -p "Type 'yes' to continue: " confirm
    [ "$confirm" = "yes" ] || die "aborted, nothing was touched"
  fi
  log "seeding demo data via MockData.TestHarness"
  (cd "$SRC_DIR" && dotnet run --project Nullref.LocumTenens.MockData.TestHarness)
  log "seed complete (clinician1@test.com / facility1@test.com, password: test)"
fi
