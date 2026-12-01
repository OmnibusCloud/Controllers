using System.Runtime.CompilerServices;

// The Lean side of a check (the process, the messages, the report, the verdict) is internal to the
// controller until its activities exist; the test project exercises it directly.
[assembly: InternalsVisibleTo("OutWit.Controller.AI.Proof.Tests")]
