# Sourced by a step whose programs are to find no git, as on a Windows machine nobody put one on: every folder of the
# path that holds a git leaves it, for this step alone, and the tests are told so.
kept=""
while IFS= read -r folder; do
  if [ -e "$folder/git" ] || [ -e "$folder/git.exe" ] || [ -e "$folder/git.cmd" ]; then
    echo "a git is hidden: $folder"
  else
    kept="$kept${kept:+:}$folder"
  fi
done < <(printf '%s\n' "$PATH" | tr ':' '\n')
export PATH="$kept" PROOF_COMPILED_GIT=none
hash -r
if command -v git; then echo "::error::a git is still on the path"; exit 1; fi
