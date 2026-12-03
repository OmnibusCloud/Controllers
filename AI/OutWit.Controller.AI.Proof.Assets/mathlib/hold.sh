#!/usr/bin/env bash
# Holds what a build or a listing printed to what pins.env states: every NAME=value of the file
# given must be the pin of that name. A pin that is empty fails too. The values seen are printed:
# after a change that is meant to move one of them they are the new pins.
#
#   hold.sh <facts.env>
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[ "$#" -eq 1 ] && [ -s "$1" ] || { echo "::error::hold.sh <facts.env>: no facts to hold"; exit 64; }
status=0
while IFS= read -r line; do
  line="${line%$'\r'}"
  name="${line%%=*}"
  [ -n "$name" ] && [ "$name" != "$line" ] || continue
  pin="$(sed -n "s|^$name=||p" "$HERE/pins.env" | tr -d '\r')"
  if [ "$pin" = "${line#*=}" ]; then
    echo "as pinned: $line"
  else
    echo "::error::$line is not the pin (${pin:-no pin})"
    status=1
  fi
done < "$1"
exit "$status"
