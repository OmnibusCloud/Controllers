#!/usr/bin/env bash
# Puts the Lean of the check profile where the tests of the category Lean look for it, held to
# the pins: the official Lean release of this platform (pins.env) and Mathlib at the commit the
# pins of the real exports name, with its compiled files from Mathlib's own cache by Mathlib's own
# tool; and the read-eval-print loop a pooled process runs, built from its pinned sources by the
# toolchain's lake. Meant for the build server (Linux, Windows under Git's bash, macOS); nothing
# here runs a proof.
#
#   get.sh <folder>
#
# Writes <folder>/lean.env with the variables the tests read, and adds them to the job's
# environment when it runs as a job of the workflow:
#   PROOF_LEAN_ROOT   the toolchain's root folder
#   PROOF_LEAN_PATH   the folders of Mathlib's compiled modules and of its packages, in the
#                     platform's own form and with its separator
#   PROOF_LEAN_MATHLIB  Mathlib's checkout: its sources at the pinned commit
#   PROOF_LEAN_REPL   the read-eval-print loop's program
# What is there already, for the same pins, is not fetched or built again.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PINS="$HERE/pins.env"
EXPORT_PINS="$HERE/../../Export/Real/pins.env"
mkdir -p "${1:?the folder Lean goes to}"
DEST="$(cd "$1" && pwd)"

pin() { sed -n "s|^$1=||p" "$2" | tr -d '\r'; }
fail() { echo "::error::$*" >&2; exit 1; }
sha() { if command -v sha256sum > /dev/null; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi; }
native() { if command -v cygpath > /dev/null; then cygpath -w "$1"; else echo "$1"; fi; }

case "$(uname -s)" in
  Linux*) PLATFORM=LINUX_X64; EXE=""; SEPARATOR=":" ;;
  Darwin*) PLATFORM=OSX_ARM64; EXE=""; SEPARATOR=":" ;;
  MINGW*|MSYS*|CYGWIN*) PLATFORM=WIN_X64; EXE=".exe"; SEPARATOR=";" ;;
  *) fail "no Lean is pinned for $(uname -s)" ;;
esac

# The official release, unpacked once.
ROOT="$DEST/lean-$(pin LEAN_VERSION "$PINS")"
read -r ASSET DIGEST <<< "$(pin "LEAN_$PLATFORM" "$PINS")"
[ -n "$ASSET" ] && [ -n "$DIGEST" ] || fail "no Lean release is pinned for $PLATFORM"
if [ ! -x "$ROOT/bin/lean$EXE" ]; then
  echo "lean: downloading $ASSET"
  started=$(date +%s)
  curl -fsSL --retry 5 --retry-delay 10 --max-time 1800 -o "$DEST/$ASSET" "https://github.com/leanprover/lean4/releases/download/v$(pin LEAN_VERSION "$PINS")/$ASSET"
  [ "$(sha "$DEST/$ASSET")" = "$DIGEST" ] || fail "$ASSET hashes to $(sha "$DEST/$ASSET"), not the pinned $DIGEST"
  rm -rf "$ROOT" && mkdir -p "$ROOT"
  (cd "$ROOT" && zstd -dc "$DEST/$ASSET" | tar -xf - --strip-components=1)
  rm -f "$DEST/$ASSET"
  echo "lean: unpacked in $(( $(date +%s) - started )) s"
fi
"$ROOT/bin/lean$EXE" --version

# Mathlib at its pinned commit, and its compiled files from Mathlib's own cache.
MATHLIB="$DEST/mathlib"
COMMIT="$(pin MATHLIB_COMMIT "$EXPORT_PINS")"
[ -n "$COMMIT" ] || fail "the pins of the real exports name no commit for Mathlib"
if [ "$(cat "$MATHLIB.ready" 2>/dev/null)" != "$COMMIT" ]; then
  started=$(date +%s)
  rm -rf "$MATHLIB" "$MATHLIB.ready" && mkdir -p "$MATHLIB"
  (
    cd "$MATHLIB"
    export GIT_TERMINAL_PROMPT=0
    git init -q
    git remote add origin "$(pin MATHLIB_REPO "$EXPORT_PINS")"
    git fetch -q --depth 1 origin "$COMMIT"
    git -c advice.detachedHead=false checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$COMMIT" ] || fail "the checkout of Mathlib is not the commit $COMMIT"
    export PATH="$ROOT/bin:$PATH" MATHLIB_CACHE_DIR="$DEST/mathlib-cache" LEAN_ABORT_ON_PANIC=1
    unset ELAN_TOOLCHAIN LEAN_SYSROOT LEAN_PATH
    lake exe cache get
  )
  echo "$COMMIT" > "$MATHLIB.ready"
  echo "mathlib: ready in $(( $(date +%s) - started )) s"
fi

# The search path: Mathlib's own build, then each package's.
SEARCH="$(native "$MATHLIB/.lake/build/lib/lean")"
for folder in "$MATHLIB"/.lake/packages/*/.lake/build/lib/lean; do
  [ -d "$folder" ] && SEARCH="$SEARCH$SEPARATOR$(native "$folder")"
done
[ -f "$MATHLIB/.lake/build/lib/lean/Mathlib.olean" ] || fail "Mathlib's compiled files are not there"

# The read-eval-print loop at its pinned commit, made for this Lean, built by the toolchain's own
# lake into a program of this platform; built again only when its pins or Lean's change.
REPL="$DEST/repl"
REPL_COMMIT="$(pin REPL_COMMIT "$PINS")"
[ -n "$REPL_COMMIT" ] || fail "no commit of the read-eval-print loop is pinned"
REPL_KEY="$REPL_COMMIT lean-$(pin LEAN_VERSION "$PINS")"
if [ "$(cat "$REPL.ready" 2>/dev/null)" != "$REPL_KEY" ]; then
  started=$(date +%s)
  rm -rf "$REPL" "$REPL.ready" && mkdir -p "$REPL"
  (
    cd "$REPL"
    export GIT_TERMINAL_PROMPT=0
    git init -q
    git remote add origin "$(pin REPL_REPO "$PINS")"
    git fetch -q --depth 1 origin "$REPL_COMMIT"
    git -c advice.detachedHead=false checkout -q FETCH_HEAD
    [ "$(git rev-parse HEAD)" = "$REPL_COMMIT" ] || fail "the checkout of the read-eval-print loop is not the commit $REPL_COMMIT"
    [ "$(tr -d '\r\n' < lean-toolchain)" = "leanprover/lean4:v$(pin LEAN_VERSION "$PINS")" ] || fail "the read-eval-print loop at $REPL_COMMIT is not made for Lean $(pin LEAN_VERSION "$PINS")"
    export PATH="$ROOT/bin:$PATH" LEAN_ABORT_ON_PANIC=1
    unset ELAN_TOOLCHAIN LEAN_SYSROOT LEAN_PATH
    lake build repl
  )
  echo "$REPL_KEY" > "$REPL.ready"
  echo "repl: built in $(( $(date +%s) - started )) s"
fi
BINARY="$REPL/.lake/build/bin/repl$EXE"
[ -f "$BINARY" ] || fail "the read-eval-print loop was not built: no $BINARY"
echo "repl: $(wc -c < "$BINARY") bytes, SHA-256 $(sha "$BINARY")"

{
  echo "PROOF_LEAN_ROOT=$(native "$ROOT")"
  echo "PROOF_LEAN_PATH=$SEARCH"
  echo "PROOF_LEAN_MATHLIB=$(native "$MATHLIB")"
  echo "PROOF_LEAN_REPL=$(native "$BINARY")"
} > "$DEST/lean.env"
cat "$DEST/lean.env"
if [ -n "${GITHUB_ENV:-}" ]; then
  cat "$DEST/lean.env" >> "$GITHUB_ENV"
fi
