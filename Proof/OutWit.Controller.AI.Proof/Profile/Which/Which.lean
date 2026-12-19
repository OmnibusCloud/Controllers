/-
The comparator of a Lean toolchain (`lake comparator`) runs the program `which` from its path and
believes what it prints. Judging two exports without its sandbox it asks three things:

* `which git` and `which env`, before it reads anything. It wants an answer, and runs neither:
  git is for projects it builds, and env starts its sandbox.
* `which <path>`, with the full path of the toolchain's own `leanchecker`. Without an answer it
  runs that path as it is.

So this program answers the first two with the bare name and nothing else. It looks at no folder of
the machine, and no answer of it is a path: were the comparator ever to run what it was told, it
would not start.
-/
def main (arguments : List String) : IO UInt32 := do
  match arguments with
  | ["git"] => IO.println "git"; return 0
  | ["env"] => IO.println "env"; return 0
  | _ => return 1
