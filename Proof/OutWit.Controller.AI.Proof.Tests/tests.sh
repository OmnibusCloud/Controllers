#!/usr/bin/env bash
# Runs the tests a filter selects and holds the run to what it must have run: a filter that selects none, or
# a test that is skipped and should not be, is a failure, not a pass.
#
#   tests.sh <category or filter> <count | all | listed>
#
#   count    the filter selects exactly so many tests, and every one passes;
#   all      it selects at least one, and every one passes;
#   listed   it selects at least one, and every one passes but those skipped.txt names for this platform: a test
#            that is skipped and not named there, or named there and not skipped, is a failure.
#
# HANG (a time as dotnet test takes it, 10m), when it is set: a test that says nothing for so long is ended, and
# the log names it. Without it the job's own limit ends the run, and nothing says which test it was.
# VERBOSITY is the console's, detailed when it is not set. The log is kept as <name>.log in the runner's temp folder, the
# name being LOG_NAME or the category.
set -euo pipefail

FILTER="${1:?the category or the filter}"
EXPECTED="${2:?how many tests it holds, all or listed}"
TESTS="${TESTS:-Proof/OutWit.Controller.AI.Proof.Tests}"
case "$FILTER" in
  *=*) NAME="${LOG_NAME:-tests}" ;;
  *) NAME="${LOG_NAME:-$FILTER}"; FILTER="Category=$FILTER" ;;
esac
LOG="${RUNNER_TEMP:-/tmp}/$NAME.log"

hang=()
[ -z "${HANG:-}" ] || hang=(--blame-hang-timeout "$HANG" --blame-hang-dump-type none)

started=$(date +%s)
code=0
dotnet test "$TESTS/OutWit.Controller.AI.Proof.Tests.csproj" -c Release --no-build --filter "$FILTER" --logger "console;verbosity=${VERBOSITY:-detailed}" ${hang[@]+"${hang[@]}"} | tee "$LOG" || code=$?
echo "$NAME took $(( $(date +%s) - started )) s"

total="$(sed -n 's/^ *Total tests: *\([0-9]*\).*/\1/p' "$LOG" | tail -1)"
passed="$(sed -n 's/^ *Passed: *\([0-9]*\).*/\1/p' "$LOG" | tail -1)"
failed="$(sed -n 's/^ *Failed: *\([0-9]*\).*/\1/p' "$LOG" | tail -1)"
grep -h '^ *MEASURE \|^ *MACHINE \|^ *REFUSED ' "$LOG" | sed 's/^ *//' || true

wrong() { echo "::error::the filter $FILTER ran ${total:-no} test(s), ${passed:-none} of them passed: $1"; exit 1; }

case "$EXPECTED" in
  listed)
    [ "${passed:-0}" -gt 0 ] || wrong "it must select at least one"
    platform="$(echo "${RUNNER_OS:?the platform, as the runner names it}" | tr '[:upper:]' '[:lower:]')"
    skipped="$(sed -n 's/^ *Skipped \([A-Za-z0-9_]*\).*/\1/p' "$LOG" | LC_ALL=C sort -u)"
    named="$(sed -n "s/^$platform  *\([A-Za-z0-9_]*\).*/\1/p" "$TESTS/skipped.txt" | LC_ALL=C sort -u)"
    if [ "$skipped" != "$named" ]; then
      LC_ALL=C diff <(echo "$named") <(echo "$skipped") | sed -n 's/^< /named in skipped.txt and not skipped: /p; s/^> /skipped and not named in skipped.txt: /p' || true
      wrong "the tests that were skipped on $platform are not those skipped.txt names"
    fi
    [ "${failed:-0}" = 0 ] || wrong "$failed failed"
    ;;
  all)
    { [ "${total:-0}" -gt 0 ] && [ "${passed:-0}" = "$total" ]; } || wrong "it must select at least one, and pass every one it selects"
    ;;
  *)
    { [ "${total:-0}" = "$EXPECTED" ] && [ "${passed:-0}" = "$EXPECTED" ]; } || wrong "it must select the $EXPECTED, and pass every one"
    ;;
esac
exit "$code"
