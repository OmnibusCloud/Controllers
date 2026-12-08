#!/usr/bin/env bash
# Puts the exports the tests of the full stage read where they look for them, each held to pins.env.
# Linux only; meant for the build server.
#
#   kits.sh <folder> <name>...        names: pfr, carleson, grh
#
# pfr and carleson are published nowhere: they are made here from the project's pinned commit, as
# whoever submits a proof would make them - the official Lean release of the project's toolchain,
# Mathlib's own build from Mathlib's cache, `lake build`, then the toolchain's `leanexport` with what
# `lake comparator` exports beside the theorems: the solution's theorems, the project's challenge
# module, and for pfr its challenge with one statement written another way, for carleson the theorem
# that rests on `sorry`. grh is downloaded from where its verification report publishes it. Every
# export is kept as <folder>/<name>-<part>.ndjson.zst; one that is there already and decompresses to
# its pinned digest is not made or fetched again. A part pinned as "-" has no pin yet: its size and
# digest are printed, for the pin.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PINS="$HERE/pins.env"
DEST="${1:?the folder the exports go to}"
shift
WORK="${PROOF_KITS_WORK:-${RUNNER_TEMP:-/tmp}/proof-kits-work}"

pin() { sed -n "s|^$1=||p" "$PINS" | tr -d '\r'; }
sha() { sha256sum "$1" | cut -d' ' -f1; }
fail() { echo "::error::$*" >&2; exit 1; }

# Whether a compressed export is there and decompresses to its pin.
kept() {
  local file="$1" bytes digest
  read -r bytes digest <<< "$2"
  [ "$digest" != "-" ] && [ -s "$file" ] && [ "$(zstd -dc "$file" | sha256sum | cut -d' ' -f1)" = "$digest" ]
}

# Holds a made export to its pin and packs it; a part with no pin yet says what it is.
hold() {
  local ndjson="$1" key="$2" file="$3" bytes digest
  read -r bytes digest <<< "$(pin "$key")"
  if [ "$digest" = "-" ] || [ -z "$digest" ]; then
    echo "::warning::$key has no pin yet: $(stat -c %s "$ndjson") $(sha "$ndjson")"
  else
    [ "$(stat -c %s "$ndjson")" = "$bytes" ] || fail "$key: the export has $(stat -c %s "$ndjson") bytes, not the pinned $bytes"
    [ "$(sha "$ndjson")" = "$digest" ] || fail "$key: the export hashes to $(sha "$ndjson"), not the pinned $digest"
  fi
  zstd -3 -T0 -q -f "$ndjson" -o "$file.part"
  mv "$file.part" "$file"
  rm -f "$ndjson"
  echo "$key: $(basename "$file"), $(stat -c %s "$file") bytes"
}

# The official release of a Lean version, unpacked once; prints its root.
toolchain() {
  local version="$1" asset digest root
  read -r asset digest <<< "$(pin "LEAN__$version")"
  [ -n "$asset" ] || fail "no Lean release is pinned for $version"
  root="$WORK/lean-$version"
  if [ ! -x "$root/bin/lake" ]; then
    mkdir -p "$WORK"
    curl -fsSL --retry 3 --max-time 1800 -o "$WORK/$asset" "https://github.com/leanprover/lean4/releases/download/v$version/$asset" >&2
    [ "$(sha "$WORK/$asset")" = "$digest" ] || fail "$asset hashes to $(sha "$WORK/$asset"), not the pinned $digest"
    rm -rf "$root" && mkdir -p "$root"
    zstd -dc "$WORK/$asset" | tar -xf - -C "$root" --strip-components=1
    rm -f "$WORK/$asset"
  fi
  echo "$root"
}

# The names an export is made with, as `lake comparator` makes its own.
names() {
  echo "$(pin EXPORT_QUOTIENT) $1 $(pin EXPORT_AXIOMS) $(pin EXPORT_PRIMITIVES)"
}

made() {
  local key="$1" name="$2" root project work all=true part
  for part in SOLUTION CHALLENGE WORDING NEGATIVE; do
    [ -n "$(pin "${key}_$part")" ] || continue
    kept "$DEST/$name-${part,,}.ndjson.zst" "$(pin "${key}_$part")" || all=false
  done
  if $all; then
    echo "$key: every export is there with its pinned digest"
    return
  fi

  root="$(toolchain "$(pin "${key}_LEAN")")"
  work="$WORK/$key"
  project="$work/project"
  rm -rf "$work" && mkdir -p "$project"
  export PATH="$root/bin:$PATH" MATHLIB_CACHE_DIR="$work/mathlib-cache" LEAN_ABORT_ON_PANIC=1 GIT_TERMINAL_PROMPT=0
  unset ELAN_TOOLCHAIN LEAN_SYSROOT

  (
    cd "$project"
    git init -q
    git remote add origin "$(pin "${key}_REPO")"
    git fetch -q --depth 1 origin "$(pin "${key}_COMMIT")"
    git checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$(pin "${key}_COMMIT")" ] || fail "$key: the checkout is not the pinned commit"
    echo "$key: Mathlib's cache"
    lake exe cache get
    echo "$key: lake build $(pin "${key}_BUILD")"
    # shellcheck disable=SC2046
    lake build $(pin "${key}_BUILD")

    echo "$key: the solution"
    # shellcheck disable=SC2046
    lake env leanexport "$(pin "${key}_SOLUTION_MODULE")" -- $(names "$(pin "${key}_THEOREMS" | tr ',' ' ')") > "$work/solution.ndjson"
    echo "$key: the challenge"
    # shellcheck disable=SC2046
    lake env leanexport "$(pin "${key}_CHALLENGE_MODULE")" -- $(names "$(pin "${key}_THEOREMS" | tr ',' ' ')") > "$work/challenge.ndjson"

    if [ -n "$(pin "${key}_NEGATIVE")" ]; then
      echo "$key: the theorem that rests on sorry"
      # shellcheck disable=SC2046
      lake env leanexport "$(pin "${key}_NEGATIVE_MODULE")" -- $(names "$(pin "${key}_NEGATIVE_THEOREM")") > "$work/negative.ndjson"
    fi

    if [ -n "$(pin "${key}_WORDING")" ]; then
      echo "$key: the challenge worded another way"
      local module wording path
      module="$(pin "${key}_WORDING_MODULE")"
      wording="$work/wording"
      mkdir -p "$wording"
      python3 -I -c '
import sys
source, target, old, new = sys.argv[1:5]
text = open(source, encoding="utf-8").read()
if old not in text:
    sys.exit("the challenge does not hold the words to change")
open(target, "w", encoding="utf-8", newline="\n").write(text.replace(old, new, 1))
' "$(pin "${key}_WORDING_FILE")" "$wording/$module.lean" "$(pin "${key}_WORDING_FROM")" "$(pin "${key}_WORDING_TO")"
      path="$(lake env printenv LEAN_PATH):$wording"
      (cd "$wording" && LEAN_PATH="$path" lean -o "$module.olean" "$module.lean")
      # shellcheck disable=SC2046
      (cd "$wording" && LEAN_PATH="$path" leanexport "$module" -- $(names "$(pin "${key}_THEOREMS" | tr ',' ' ')")) > "$work/wording.ndjson"
    fi
  )

  for part in SOLUTION CHALLENGE WORDING NEGATIVE; do
    [ -n "$(pin "${key}_$part")" ] || continue
    hold "$work/${part,,}.ndjson" "${key}_$part" "$DEST/$name-${part,,}.ndjson.zst"
  done
  rm -rf "$work"
}

published() {
  local key="$1" name="$2" part file blob bytes digest
  for part in SOLUTION CHALLENGE; do
    file="$DEST/$name-${part,,}.ndjson.zst"
    read -r bytes blob <<< "$(pin "${key}_${part}_BLOB")"
    if [ -s "$file" ] && [ "$(sha "$file")" = "$blob" ]; then
      echo "$key: $(basename "$file") is there, with the pinned digest"
      continue
    fi
    echo "$key: downloading the ${part,,}"
    curl -fsSL --retry 5 --retry-delay 10 --max-time 5400 -o "$file.part" "$(pin "${key}_PAGE")/$(pin "${key}_${part}_FILE")"
    [ "$(stat -c %s "$file.part")" = "$bytes" ] && [ "$(sha "$file.part")" = "$blob" ] || fail "$key: the ${part,,} hashes to $(sha "$file.part"), not the pinned $blob"
    read -r bytes digest <<< "$(pin "${key}_$part")"
    [ "$(zstd -dc "$file.part" | sha256sum | cut -d' ' -f1)" = "$digest" ] || fail "$key: the ${part,,} does not decompress to the pinned $digest"
    mv "$file.part" "$file"
  done
}

mkdir -p "$DEST"
for name in "$@"; do
  case "$name" in
    pfr) made PFR pfr ;;
    carleson) made CARLESON carleson ;;
    grh) published GRH grh ;;
    *) fail "no kit is called $name" ;;
  esac
done
ls -l "$DEST"
