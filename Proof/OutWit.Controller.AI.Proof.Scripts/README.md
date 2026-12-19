# OutWit.Controller.AI.Proof.Scripts

Content-only NuGet package that ships the bundled `.wit` job scripts of the
`OutWit.Controller.AI.Proof` controller. There is no managed assembly in this package: the script
texts and a consumer-side MSBuild `.targets` file that stages them into `$(OutputPath)@Scripts/`,
the layout the runtime reads at start-up. The scripts run on the controller's activities, so a project that takes
this package references the controller's package `OutWit.Controller.AI.Proof` too: its targets stage the
controller's module into `$(OutputPath)@Controllers/proof.module/`.

**Status: 1.0.2, not on nuget.org yet.** The six scripts of both modes: the run of `check` with the scripts around
it, and the run of `replay` with its preflight.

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

- **ProofRun** checks a set of Lean 4 proofs on the machines of the pool. Nine fan-outs follow one another: the
  items, each on one machine; the items without an answer, on two; a sample of the acceptances and one of the other
  answers that rest on one machine, and every acceptance whose export another item has as well, on two more; what those left open, on three; the challenges of the accepted items, exported on two; those whose exports differ or are too few, on three more; the accepted
  items' exports confirmed against them, on two; the confirmations that were left open, on three; and the accepted
  items whose export two machines refused at the pre-check of its confirmation, checked again on three. One with
  nothing to send is empty, as the last is in a run without such a refusal. The two of the confirmations go to any
  machine with 4 GB of memory, the others to machines with about 16 GB.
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

What an application sends, what each document says and what a lab can rely on is the controller's
[`docs/application.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/application.md);
the limits and the words are its
[`docs/capabilities.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/capabilities.md).

## Compatibility

The scripts call activities that the controller takes from the version the project's reference names as its lower
bound on: `ProofRun`'s second round of the challenges among them. The controller holds a run to its fan-outs in
their order, so a controller from that version on ends a run of an earlier `ProofRun` in words, and an earlier
controller a run of this one: a server takes both packages together. The package will depend on the controller by a
half-open range, as the repository's decision record on scripts and controller versions has it: from the first
version these scripts run on up to the next major, exclusive. No version of the controller is published yet, and a
reference to a package no feed has breaks every restore, so the reference stands in the project as a comment, and a
test of the controller's tests holds it there with its range. At the first publication the model and the controller
are published first, the reference is made a part of the project, and this package follows. The reference states
which controllers the scripts work with; it does not stage the module, which comes from the controller's package a
project references itself. The build server builds a project that references both packages and loads the module it
gets.
