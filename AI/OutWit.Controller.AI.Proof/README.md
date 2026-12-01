# OutWit.Controller.AI.Proof

Lean 4 proofs checked on the machines of one trust domain.

**Status: 0.1.0, not published, off by default.** The controller's manifest says
`"installByDefault": false`: a cloud installs it only on the machines it was accepted for. This
version holds the Lean side of a check, as internal code, and no activity: the controller's own
Lean module, one assembled item run through a fresh Lean process under caps on its whole process
tree, and the verdict read from what Lean said. The data side (the reader of a Lean export with
its pre-check, and the language layer that sanitizes and assembles the texts) is
[`OutWit.Controller.AI.Proof.Model`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof.Model/README.md).
