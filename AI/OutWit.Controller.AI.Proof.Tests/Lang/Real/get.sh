#!/usr/bin/env bash
# Puts the texts where the tests of the categories Golden and Sources look for them, each held
# to its pins. Linux only; meant for the build server. No Lean runs here: the texts are read.
#
#   get.sh <folder> <name>...        names: golden, sources
#
# golden   the 646 check items of golden/list.tsv, rebuilt from the pinned file of a public
#          dataset and held, text by text, to the hashes of the list: <folder>/golden/items.jsonl
# sources  every .lean file of Mathlib's repository at the commit the pins of the real exports
#          name for Mathlib, fetched by that commit: <folder>/mathlib/, with the commit beside it
#
# What is there already, for the same pins, is not fetched again.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PINS="$HERE/pins.env"
EXPORT_PINS="$HERE/../../Export/Real/pins.env"
mkdir -p "${1:?the folder the texts go to}"
DEST="$(cd "$1" && pwd)"
shift
WORK="${PROOF_LANG_WORK:-${RUNNER_TEMP:-/tmp}/proof-lang-work}"

pin() { sed -n "s|^$1=||p" "$2" | tr -d '\r'; }
sha() { sha256sum "$1" | cut -d' ' -f1; }
fail() { echo "::error::$*" >&2; exit 1; }

golden() {
  local out="$DEST/golden/items.jsonl" parquet="$WORK/numina.parquet" stamp
  stamp="$(sha "$HERE/golden/list.tsv") $(sha "$HERE/golden/items.py") $(sha "$HERE/golden/fetch.py") $(pin NUMINA_SHA256 "$PINS")"
  if [ -s "$out" ] && [ "$(cat "$out.stamp" 2>/dev/null)" = "$stamp" ]; then
    echo "golden: $(wc -l < "$out") items are there, made from this list and this file"
    return
  fi

  mkdir -p "$WORK" "$DEST/golden"
  echo "golden: downloading the dataset's file"
  curl -fsSL --retry 5 --retry-delay 10 --max-time 900 -o "$parquet" "$(pin NUMINA_URL "$PINS")"
  [ "$(stat -c %s "$parquet")" = "$(pin NUMINA_BYTES "$PINS")" ] || fail "golden: the file has $(stat -c %s "$parquet") bytes, not the pinned $(pin NUMINA_BYTES "$PINS")"
  [ "$(sha "$parquet")" = "$(pin NUMINA_SHA256 "$PINS")" ] || fail "golden: the file hashes to $(sha "$parquet"), not the pinned $(pin NUMINA_SHA256 "$PINS")"

  # The reader of the file goes into a folder of its own, not into the system's Python.
  python3 -m pip install --quiet --disable-pip-version-check --target "$WORK/python" "pyarrow==$(pin PYARROW_VERSION "$PINS")"
  PYTHONPATH="$WORK/python" python3 "$HERE/golden/fetch.py" --parquet "$parquet" --list "$HERE/golden/list.tsv" --out "$out" \
    || fail "golden: the texts rebuilt from the dataset are not the texts of the list"
  echo "$stamp" > "$out.stamp"
  rm -f "$parquet"
  echo "golden: $(wc -l < "$out") items, $(stat -c %s "$out") bytes"
}

sources() {
  local repo commit out="$DEST/mathlib" checkout="$WORK/mathlib"
  repo="$(pin MATHLIB_REPO "$EXPORT_PINS")"
  commit="$(pin MATHLIB_COMMIT "$EXPORT_PINS")"
  [ -n "$repo" ] && [ -n "$commit" ] || fail "sources: the pins of the real exports name no repository or no commit for Mathlib"
  if [ "$(cat "$out.commit" 2>/dev/null)" = "$commit" ] && [ -d "$out" ]; then
    echo "sources: $(find "$out" -name '*.lean' | wc -l) files of $commit are there"
    return
  fi

  rm -rf "$checkout" "$out" && mkdir -p "$checkout" "$out"
  (
    cd "$checkout"
    export GIT_TERMINAL_PROMPT=0
    git init -q
    git remote add origin "$repo"
    git fetch -q --depth 1 origin "$commit"
    git -c advice.detachedHead=false -c core.autocrlf=false checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$commit" ] || fail "sources: the checkout is not the pinned commit"
    # Every .lean file the commit holds, at its path; nothing else of the repository is kept.
    git ls-files -z -- '*.lean' | xargs -0 cp --parents -t "$out"
  )
  echo "$commit" > "$out.commit"
  rm -rf "$checkout"
  echo "sources: $(find "$out" -name '*.lean' | wc -l) files, $(du -sb "$out" | cut -f1) bytes, of $commit"
}

for name in "$@"; do
  case "$name" in
    golden) golden ;;
    sources) sources ;;
    *) fail "no text is called $name" ;;
  esac
done
