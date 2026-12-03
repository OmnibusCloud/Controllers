#!/usr/bin/env bash
# Builds the asset of the check profile: the compiled files of Mathlib v4.36.0, fetched by
# Mathlib's own cache tool for the pinned commit and packed into one archive with the manifest of
# what Lean reads of them, Mathlib's licence and the notices. Meant for the build server (Linux):
# it downloads about 1.3 GB and needs about 12 GB of disk.
#
#   build.sh <out-dir> <work-dir>
#
# Writes into <out-dir>: the archive (pins.env: ASSET_FILE), manifest.tsv, LICENSE,
# THIRD-PARTY-NOTICES.txt, facts.env (what pins.env states, as built) and SHA256SUMS. The same
# pins give the same bytes: in another folder, on another machine. <work-dir> is left as it is.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[ "$#" -eq 2 ] || { echo "usage: build.sh <out-dir> <work-dir>" >&2; exit 64; }
OUT="$(mkdir -p "$1" && cd "$1" && pwd)"
WORK="$(mkdir -p "$2" && cd "$2" && pwd)"
# shellcheck disable=SC1091
. "$HERE/pins.env"

fail() { echo "::error::$*" >&2; exit 1; }
started=$(date +%s)
took() { echo "== $1: $(( $(date +%s) - started )) s"; started=$(date +%s); }

echo "== Lean $LEAN_VERSION"
curl -fsSL --retry 5 --retry-delay 10 --max-time 1800 -o "$WORK/$LEAN_LINUX_X64_FILE" "$LEAN_URL/$LEAN_LINUX_X64_FILE"
echo "$LEAN_LINUX_X64_SHA256  $WORK/$LEAN_LINUX_X64_FILE" | sha256sum -c -
mkdir -p "$WORK/lean"
zstd -dc "$WORK/$LEAN_LINUX_X64_FILE" | tar -xf - -C "$WORK/lean" --strip-components=1
"$WORK/lean/bin/lean" --version
took "the toolchain"

# Mathlib at its commit; lake resolves the packages its lake-manifest.json pins and builds the
# cache tool; "get-" downloads the compiled files and unpacks nothing.
echo "== Mathlib $MATHLIB_TAG, $MATHLIB_COMMIT"
mkdir -p "$WORK/mathlib"
cd "$WORK/mathlib"
export GIT_TERMINAL_PROMPT=0
git init -q
git remote add origin "$MATHLIB_REPO"
git fetch -q --depth 1 origin "$MATHLIB_COMMIT"
git -c advice.detachedHead=false checkout -q FETCH_HEAD
[ "$(git rev-parse HEAD)" = "$MATHLIB_COMMIT" ] || fail "the checkout of Mathlib is not the commit $MATHLIB_COMMIT"
[ "$(tr -d '\r\n' < lean-toolchain)" = "leanprover/lean4:v$LEAN_VERSION" ] || fail "Mathlib at $MATHLIB_COMMIT is not made for Lean $LEAN_VERSION"
export PATH="$WORK/lean/bin:$PATH" MATHLIB_CACHE_DIR="$WORK/cache"
unset ELAN_TOOLCHAIN LEAN_SYSROOT LEAN_PATH
lake exe cache get-
took "Mathlib's compiled files"
files="$(find "$WORK/cache" -maxdepth 1 -name '*.ltar' | wc -l | tr -d ' ')"
[ "$files" = "$LTAR_FILES" ] || fail "Mathlib's cache gave $files files for the commit, not $LTAR_FILES"

# What Lean reads of them: unpacked into an empty folder by the toolchain's leantar, as a node does.
echo "== the manifest"
mkdir -p "$WORK/environment"
( cd "$WORK/environment" && find "$WORK/cache" -maxdepth 1 -name '*.ltar' | "$WORK/lean/bin/leantar" -x - )
python3 -I "$HERE/manifest.py" make "$WORK/environment" "$OUT/manifest.tsv" | tee "$OUT/facts.env"
took "unpacked and listed"

echo "== the notices"
cp LICENSE "$OUT/LICENSE"
python3 -I "$HERE/notices.py" "$WORK/mathlib" "$OUT/manifest.tsv" "$OUT/THIRD-PARTY-NOTICES.txt"
took "the notices"

echo "== $ASSET_FILE"
python3 -I "$HERE/pack.py" "$WORK/cache" "$OUT/manifest.tsv" "$OUT/LICENSE" "$OUT/THIRD-PARTY-NOTICES.txt" "$OUT/$ASSET_FILE" | tee -a "$OUT/facts.env"
took "packed"
( cd "$OUT" && sha256sum "$ASSET_FILE" manifest.tsv LICENSE THIRD-PARTY-NOTICES.txt facts.env | tee SHA256SUMS )
