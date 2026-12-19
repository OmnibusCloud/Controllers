#!/usr/bin/env bash
# Puts the texts where the tests of the categories Golden and Sources look for them, each held
# to its pins. Linux only; meant for the build server. No Lean runs here: the texts are read.
#
#   get.sh <folder> <name>...        names: golden, sources, libraries
#
# golden     the 646 check items of golden/list.tsv, rebuilt from the pinned file of a public
#            dataset and held, text by text, to the hashes of the list: <folder>/golden/items.jsonl
# sources    every .lean file of Mathlib's repository at the commit the pins of the real exports
#            name for Mathlib, fetched by that commit: <folder>/mathlib/, with the commit and the
#            repository's lake-manifest.json beside it
# libraries  every .lean file Mathlib is built from and does not hold: Lean's own sources at the
#            commit the pins of the real exports name for Mathlib's Lean, and every package of
#            Mathlib's manifest at the commit the manifest names: <folder>/libraries/<name>/, with
#            the list of names, repositories and commits beside it. Needs the sources first.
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

# Every .lean file of one repository at one commit, fetched by that commit, at its path under a
# folder: <repository> <commit> <folder> [<path the files are under>]. Only that path is checked out.
lean_files() {
  local repo="$1" commit="$2" out="$3" under="${4:-}" checkout="$WORK/checkout"
  rm -rf "$checkout" "$out" && mkdir -p "$checkout" "$out"
  (
    cd "$checkout"
    export GIT_TERMINAL_PROMPT=0
    git init -q
    git remote add origin "$repo"
    if [ -n "$under" ]; then
      git config core.sparseCheckout true
      echo "/$under/" > .git/info/sparse-checkout
      git fetch -q --depth 1 --filter=blob:none origin "$commit"
    else
      git fetch -q --depth 1 origin "$commit"
    fi
    git -c advice.detachedHead=false -c core.autocrlf=false checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$commit" ] || fail "the checkout of $repo is not the commit $commit"
    git ls-files -z -- ":(glob)${under:+$under/}**/*.lean" | xargs -0 -r cp --parents -t "$out"
    [ -f lake-manifest.json ] && cp lake-manifest.json "$out.manifest.json" || true
  )
  rm -rf "$checkout"
}

sources() {
  local repo commit out="$DEST/mathlib"
  repo="$(pin MATHLIB_REPO "$EXPORT_PINS")"
  commit="$(pin MATHLIB_COMMIT "$EXPORT_PINS")"
  [ -n "$repo" ] && [ -n "$commit" ] || fail "sources: the pins of the real exports name no repository or no commit for Mathlib"
  if [ "$(cat "$out.commit" 2>/dev/null)" = "$commit" ] && [ -d "$out" ] && [ -s "$out.manifest.json" ]; then
    echo "sources: $(find "$out" -name '*.lean' | wc -l) files of $commit are there"
    return
  fi

  rm -f "$out.commit" "$out.manifest.json"
  lean_files "$repo" "$commit" "$out"
  [ -s "$out.manifest.json" ] || fail "sources: Mathlib's commit holds no lake-manifest.json"
  echo "$commit" > "$out.commit"
  echo "sources: $(find "$out" -name '*.lean' | wc -l) files, $(du -sb "$out" | cut -f1) bytes, of $commit"
}

libraries() {
  local out="$DEST/libraries" manifest="$DEST/mathlib.manifest.json" lean list
  [ -s "$manifest" ] || fail "libraries: Mathlib's manifest is not there: fetch the sources first"
  lean="$(pin MATHLIB_LEAN_GITHASH "$EXPORT_PINS")"
  [ -n "$lean" ] || fail "libraries: the pins of the real exports name no commit of Lean for Mathlib"

  # One line a source: its name, its repository, its commit. Lean first, then the manifest's packages.
  list="$(printf 'lean %s %s\n' "$(pin LEAN_REPO "$PINS")" "$lean"
    python3 -c 'import json, sys
for package in json.load(open(sys.argv[1]))["packages"]:
    print(package["name"], package["url"], package["rev"])' "$manifest")"
  if [ -d "$out" ] && [ "$(cat "$out.list" 2>/dev/null)" = "$list" ]; then
    echo "libraries: $(find "$out" -name '*.lean' | wc -l) files of $(echo "$list" | wc -l) sources are there"
    return
  fi

  rm -rf "$out" "$out.list" && mkdir -p "$out"
  while read -r name repo commit; do
    case "$name" in *[!A-Za-z0-9_-]*|"") fail "libraries: the manifest names a package $name" ;; esac
    if [ "$name" = lean ]; then lean_files "$repo" "$commit" "$out/$name" src < /dev/null; else lean_files "$repo" "$commit" "$out/$name" < /dev/null; fi
    rm -f "$out/$name.manifest.json"
    echo "libraries: $name $commit: $(find "$out/$name" -name '*.lean' | wc -l) files"
  done <<< "$list"
  echo "$list" > "$out.list"
  echo "libraries: $(find "$out" -name '*.lean' | wc -l) files, $(du -sb "$out" | cut -f1) bytes"
}

for name in "$@"; do
  case "$name" in
    golden) golden ;;
    sources) sources ;;
    libraries) libraries ;;
    *) fail "no text is called $name" ;;
  esac
done
