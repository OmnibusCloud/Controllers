#!/usr/bin/env bash
# Puts real exports where the tests of the categories Exports and Mathlib look for them, each
# held to pins.env. Linux only; meant for the build server.
#
#   get.sh <folder> <name>...        names: grh, pfr, carleson, mathlib
#
# grh is downloaded from where its authors publish it. The others are published nowhere: they
# are made here, from the project's pinned commit, as whoever submits a proof would make them -
# the official Lean release for the project's toolchain, Mathlib's own build from Mathlib's
# cache, `lake build`, then the toolchain's `leanexport` of the project's theorems with what
# `lake comparator` exports beside them. An export is kept as <folder>/<file>.ndjson.zst; one
# that is there already and still has the pinned digest is not fetched or made again.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PINS="$HERE/pins.env"
DEST="${1:?the folder the exports go to}"
shift
WORK="${PROOF_EXPORTS_WORK:-${RUNNER_TEMP:-/tmp}/proof-exports-work}"

# What `lake comparator` exports beside the theorems: the quotient, the three standard axioms,
# and the constants the kernels treat as built in. The order is part of the export's bytes.
QUOTIENT="Quot Quot.mk Quot.lift Quot.ind"
AXIOMS="propext Quot.sound Classical.choice"
PRIMITIVES="Nat.add Nat.sub Nat.mul Nat.pow Nat.gcd Nat.div Nat.mod Nat.beq Nat.ble Nat.land Nat.lor Nat.xor Nat.shiftLeft Nat.shiftRight String.ofList Char.ofNat List eagerReduce Nat String String.mk Char optParam autoParam semiOutParam outParam"

pin() { sed -n "s|^$1=||p" "$PINS" | tr -d '\r'; }
sha() { sha256sum "$1" | cut -d' ' -f1; }
fail() { echo "::error::$*" >&2; exit 1; }

# Whether the compressed export is there and decompresses to the pinned bytes.
kept() {
  local file="$1" digest="$2"
  [ -s "$file" ] && [ "$(zstd -dc "$file" | sha256sum | cut -d' ' -f1)" = "$digest" ]
}

published() {
  local key="$1"
  local file="$DEST/$(pin "${key}_FILE")" url blob
  url="$(pin "${key}_URL")"
  blob="$(pin "${key}_BLOB_SHA256")"
  if [ -s "$file" ] && [ "$(sha "$file")" = "$blob" ]; then
    echo "$key: $(basename "$file") is there, with the pinned digest"
    return
  fi
  echo "$key: downloading $url"
  curl -fsSL --retry 5 --retry-delay 10 --max-time 5400 -o "$file.part" "$url"
  [ "$(sha "$file.part")" = "$blob" ] || fail "$key: the download hashes to $(sha "$file.part"), not the pinned $blob"
  mv "$file.part" "$file"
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

made() {
  local key="$1"
  local file="$DEST/$(pin "${key}_FILE")" digest bytes root project names ndjson
  digest="$(pin "${key}_SHA256")"
  bytes="$(pin "${key}_BYTES")"
  if kept "$file" "$digest"; then
    echo "$key: $(basename "$file") is there, and decompresses to the pinned digest"
    return
  fi

  root="$(toolchain "$(pin "${key}_LEAN")")"
  project="$WORK/$key/project"
  ndjson="$WORK/$key/export.ndjson"
  rm -rf "$WORK/$key" && mkdir -p "$project"

  (
    cd "$project"
    export PATH="$root/bin:$PATH" MATHLIB_CACHE_DIR="$WORK/$key/mathlib-cache" LEAN_ABORT_ON_PANIC=1 GIT_TERMINAL_PROMPT=0
    unset ELAN_TOOLCHAIN LEAN_SYSROOT

    git init -q
    git remote add origin "$(pin "${key}_REPO")"
    git fetch -q --depth 1 origin "$(pin "${key}_COMMIT")"
    git checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$(pin "${key}_COMMIT")" ] || fail "$key: the checkout is not the pinned commit"

    echo "$key: Mathlib's cache"
    lake exe cache get
    if [ -n "$(pin "${key}_BUILD")" ]; then
      echo "$key: lake build $(pin "${key}_BUILD")"
      # shellcheck disable=SC2046
      lake build $(pin "${key}_BUILD")
    fi

    echo "$key: leanexport $(pin "${key}_MODULE")"
    if [ -n "$(pin "${key}_THEOREMS")" ]; then
      names="$QUOTIENT $(pin "${key}_THEOREMS" | tr ',' ' ') $AXIOMS $PRIMITIVES"
      # shellcheck disable=SC2086
      lake env leanexport "$(pin "${key}_MODULE")" -- $names > "$ndjson"
    else
      lake env leanexport "$(pin "${key}_MODULE")" > "$ndjson"
    fi
  )

  [ "$(stat -c %s "$ndjson")" = "$bytes" ] || fail "$key: the export has $(stat -c %s "$ndjson") bytes, not the pinned $bytes"
  [ "$(sha "$ndjson")" = "$digest" ] || fail "$key: the export hashes to $(sha "$ndjson"), not the pinned $digest"
  zstd -3 -T0 -q -f "$ndjson" -o "$file.part"
  mv "$file.part" "$file"
  rm -rf "$WORK/$key"
  echo "$key: $(basename "$file"), $(stat -c %s "$file") bytes"
}

mkdir -p "$DEST"
for name in "$@"; do
  case "$name" in
    grh) published GRH ;;
    pfr) made PFR ;;
    carleson) made CARLESON ;;
    mathlib) made MATHLIB ;;
    *) fail "no export is called $name" ;;
  esac
done
ls -l "$DEST"
