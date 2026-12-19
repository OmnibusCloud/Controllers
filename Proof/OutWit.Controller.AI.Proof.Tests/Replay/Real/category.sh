#!/usr/bin/env bash
# Runs the tests of one category of the full stage and holds the run to its count: the filter must
# select exactly the tests named, and every one must pass. A filter that selects none, one more or one
# less is a failure, not a pass.
#
#   category.sh <category> <count>
set -euo pipefail

CATEGORY="${1:?the category}"
COUNT="${2:?how many tests it holds}"
TESTS="${TESTS:-Proof/OutWit.Controller.AI.Proof.Tests}"
LOG="${RUNNER_TEMP:-/tmp}/$CATEGORY.log"

started=$(date +%s)
set +e
dotnet test "$TESTS/OutWit.Controller.AI.Proof.Tests.csproj" -c Release --no-build --filter "Category=$CATEGORY" --logger "console;verbosity=detailed" | tee "$LOG"
set -e
echo "$CATEGORY took $(( $(date +%s) - started )) s"
total="$(sed -n 's/^ *Total tests: *\([0-9]*\).*/\1/p' "$LOG" | tail -1)"
passed="$(sed -n 's/^ *Passed: *\([0-9]*\).*/\1/p' "$LOG" | tail -1)"
grep -h '^ *MEASURE \|^ *MACHINE \|^ *REFUSED ' "$LOG" | sed 's/^ *//' || true
if [ "${total:-0}" != "$COUNT" ] || [ "${passed:-0}" != "$COUNT" ]; then
  echo "::error::the filter Category=$CATEGORY ran ${total:-no} test(s), ${passed:-none} of them passed: it must select the $COUNT, and pass every one"
  exit 1
fi
