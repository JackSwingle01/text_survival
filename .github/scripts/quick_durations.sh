#!/usr/bin/env bash
# Quick tests stay quick: no test outside the LongRun and Slow tiers takes over 5 s.
# Usage: quick_durations.sh [--warn]   (run from the repo root, after a quick-tier run wrote TestResults/*.trx)
#
# A time in the parallel run includes waiting on other tests, so it only screens: what it flags runs
# again alone and serially, and that run gates. Tiered compilation is off for that run: a short process
# otherwise runs the sim's hot code unoptimized for its first seconds.
# --warn (the PR check): findings are ::warning:: annotations and the exit is 0. The nightly run gates.
set -euo pipefail

warn=()
[ "${1:-}" = "--warn" ] && warn=(--warn)

# The screen never warns: a parallel run's times are inflated, so only the serial re-run's count.
check=(python3 .github/scripts/test_durations.py --max-seconds 5)
mapfile -t trx < <(grep -l "Sim.Tests.dll" TestResults/*.trx)
# Its ::error:: lines become plain text: only the serial re-run annotates.
if out=$("${check[@]}" "${trx[@]}"); then
  echo "$out"
  # A clean screen is a clean night: the report needs the file to tell it from a job that never ran.
  if [ -n "${NIGHTLY_FAILED_TRX:-}" ]; then "${check[@]}" --failed-trx "$NIGHTLY_FAILED_TRX" "${trx[@]}" >/dev/null; fi
  exit 0
fi
# shellcheck disable=SC2001 # sed rewrites the start of every line; a parameter expansion sees one string
echo "$out" | sed 's/^::error::/screen: /'
mapfile -t over < <("${check[@]}" --names-only "${trx[@]}")
[ ${#over[@]} -gt 0 ] || exit 1 # failed for another reason, shown above
filter=$(printf 'FullyQualifiedName=%s|' "${over[@]}")
echo "Re-running ${#over[@]} flagged test(s) alone and serially:"
DOTNET_TieredCompilation=0 dotnet test rebuild/Sim.Tests -c Release --no-build --no-restore --filter "${filter%|}" \
  --logger "trx;LogFileName=$PWD/TestResults/isolated/alone.trx" -- xUnit.ParallelizeTestCollections=false
# NIGHTLY_FAILED_TRX: where to write the breaches as failed results, for the nightly report.
[ -n "${NIGHTLY_FAILED_TRX:-}" ] && check+=(--failed-trx "$NIGHTLY_FAILED_TRX")
"${check[@]}" "${warn[@]}" TestResults/isolated/alone.trx
