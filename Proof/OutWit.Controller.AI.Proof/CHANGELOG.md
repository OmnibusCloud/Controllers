# Changes of the Proof controller

The versions of `OutWit.Controller.AI.Proof` that changed what a machine does, what a document says or what a run
needs. The model package keeps its own version: 1.0.0 up to 1.0.10, 1.1.0 from 1.0.11 on.

## 1.0.11

- A package's reference names every export its entries need, and an answer's every export its rows have
  (`ExportBlobIds` of `ProofBatchData` and `ProofResultBatchData`, Model 1.1.0). The platform keeps and carries the
  blobs that a parameter or a returned value names, and opens none to look for more. The exports of a `check` were named
  inside the packages' and the answers' blobs alone. So they lived 24 hours, and a run that took longer lost its first
  ones: their rows ended accepted and `unverified`. And where the machines of another server store their blobs with that
  server, an export did not come back at all.
- A machine refuses a package with an entry that needs an export the package does not name (`package_invalid`), and
  fetches none of them. The server drops an answer that names other exports than its rows have (`content`).
- The server and the machines move together, as with every version. No verdict, key, document or script is another one,
  and nothing changes for an application.

## 1.0.10

- On macOS the memory cap of a verification (`compare`, `kernel`) holds what its programs hold, their physical
  footprint. It held their resident memory, which counts pages they have given back for as long as the machine has
  memory free. A large export (the shorter RH/GRH formalization) ended `memory_cap` on a Mac with much memory free, and
  had been accepted by the same Mac with less. No verdict was ever wrong by it: the copy had no answer, and the
  certificate said so. The peak a copy tells is of the same measure.

## 1.0.9

What a machine lacks is never said of a proof:

- A file of the library that a machine short of memory could not read ended a `replay` as an answer about the project
  (`challenge_error`, `load_error`). It is no answer now, and the program is run once more, with the rule by which
  imports of the library wait for each other, as a `check`'s are.
- A machine without the memory for a program of a `replay`, or whose disk was full while an export was written, says so
  (`memory_insufficient`, `disk_insufficient`) and is replaced by another, where it said `unsupported` or `crashed`.
- A failure of a machine that nobody foresaw gives back the one package and no longer everything the machine was given.

One row no longer costs its package:

- A message is normalised until nothing of it changes, and a count of heartbeats is cut to the most a row may say: the
  server refused the whole package for a row with a text such as `"//C:/x"`, or with the count of a long compiled
  evaluation.

A run that did not do what its plan made is not settled:

- A fan-out whose packages never reached the script (a plan that ended cancelled, on an engine before 2.0.1) ends the run
  in words, where it read as "nothing to send".
- An answer of a `replay` without a text it must have, or with a word or a number no node gives, is refused as unreadable
  and ends nothing.
- Two batches of modules that failed at different modules are sent again; they counted as the package's fault.

The machines:

- On Linux and macOS the controller's programs end when the client is quit.
- A batch of modules, or a package of a `check`, that begins while other work holds the machine uses all of the machine
  once that work has ended; it kept the one process it had begun with.
- The compiled form asks for the disk before it fetches, and again when the files are unpacked.
- The commit a verification leaves to other programs on Windows is counted right when the page file grows.
- Nothing is left of the folder a replay profile was made in. Four exports are sent at a time.
- The packages of nanoda are dealt by what nanoda takes, a quarter of the comparator's time for a byte.

The documents:

- The provenance of a `replay` names the kernels that ran, and a check's never a sandbox.
- What was said wrongly or not at all: that a `check` has no sandbox on any system, how long a run may take, that two
  clients on one computer are two machines, the digest of the `check` profile, the bounds of time and memory.
