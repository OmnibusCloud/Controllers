# OutWit.Controller.AI.Proof.Scripts

Content-only NuGet package that ships the bundled `.wit` job scripts of the
`OutWit.Controller.AI.Proof` controller. There is no managed assembly in this package: the script
texts and a consumer-side MSBuild `.targets` file that stages them into `$(OutputPath)@Scripts/`,
the layout the runtime reads at start-up.

**Status: 0.2.0, not published. The run of `check` and the scripts around it, and the run of `replay` with its preflight.**

## Contents

| Script | Job signature | Gives |
|---|---|---|
| `ProofRun.wit` | `ProofRun(Blob:items, ProofCheckOptions:opts)` | `results`, `report`, `integrity`, `provenance`: a blob each |
| `ProofPreflight.wit` | `ProofPreflight(Blob:items, ProofCheckOptions:opts)` | `result`: a `ProofCheckPreflight` |
| `ProofPrepareProfile.wit` | `ProofPrepareProfile(String:profile)` | `result`: a `ProofPreparationCollection` |
| `ProofRuntimeDiagnostics.wit` | `ProofRuntimeDiagnostics()` | `result`: a `ProofRuntimeDiagnostics`; `capabilities`: a blob |
| `ProofReplay.wit` | `ProofReplay(Blob:manifest, Blob:challenge, Blob:project, ProofReplayOptions:opts)` | `certificate`, `report`, `integrity`, `provenance`: a blob each |
| `ProofReplayPreflight.wit` | `ProofReplayPreflight(Blob:manifest, Blob:challenge, Blob:project, ProofReplayOptions:opts)` | `result`: a `ProofReplayPreflight` |

## What they do

- **ProofRun** checks a set of Lean 4 proofs on the machines of the pool. Seven fan-outs follow one another: the
  items, each on one machine; the items without an answer, on two; a sample of the acceptances and one of the other
  answers that rest on one machine, and every acceptance whose export another item has as well, on two more; what those left open, on three; the challenges of the accepted items, exported on three; the accepted
  items' exports confirmed against them, on two; and the confirmations that were left open, on three. One with
  nothing to send is empty. The first five go to machines with about 16 GB of memory, the last two to any with 4 GB.
  The documents are the same whatever the order the machines answered in, and name none of them.
- **ProofPreflight** reads the item set as a run reads it and says what the set and the options come to:
  how many rows are taken and why the others are refused, the options as numbers, the packages a run would
  make, the nominal bound of the items' budgets, and what a run would move. No machine is sent anything.
- **ProofPrepareProfile** makes the pinned Lean and Mathlib ready on the machines of the pool ahead of a run,
  so that the run's first packages do not wait for them. `profile` is the profile's id, or an empty text for
  the controller's own; another one is refused. The server counts the machines that can take the preparation
  and sends one to each. It names no machine, so this is a plan and not a promise: a machine that comes or
  goes meanwhile may be given two, the second of which finds everything there, and another none, which then
  makes the profile ready with its first package. When the server cannot count its machines, or there is
  none, the job fails and says so. A machine too small for the library is given the toolchain alone, with
  which it confirms. `result` has one entry for each preparation: what is held, what it took, or why it is
  not held; nothing in it names the machine.
- **ProofRuntimeDiagnostics** says what the controller of the server carries and can do, and gives the
  capabilities document (`proof-capabilities/1`): everything a form needs without a run, with the pool in
  totals when the server can say them.
- **ProofReplay** certifies one submission: a manifest, the job owner's challenge, and the export or the archive of
  compiled files the manifest names. Five steps follow one another, each sent once to two machines and, for the
  packages whose answers were short or differ, once more to three: the revision's profile when it is not the `check`
  profile's, the challenge's export on it, the compiled form's export with its statement check, the fast stage's
  batches across the group's width, and the comparator and nanoda on the export. A step with nothing to send is
  empty. The documents name no machine.
- **ProofReplayPreflight** says what a submission and its options come to, within bounds, and asks no machine: what
  a run would refuse, the profile it needs and the caps its copies would run under.

What the documents say and what a lab can rely on is in the controller's
[`docs/capabilities.md`](../OutWit.Controller.AI.Proof/docs/capabilities.md).

## Compatibility

The scripts call activities the controller has since 0.2.0. The package will depend on the controller by a
half-open range, as the repository's decision record on scripts and controller versions has it, from the
first version of the controller that is published. No version is yet, so the reference stands in the project
as a comment, and a test of the controller's tests holds it there.
