using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// One golden run: a fixture ledger, as a settlement would leave it, and the rows of the answer each
/// settled chunk takes.
/// </summary>
/// <param name="Name">The run's name: its folder of golden documents.</param>
/// <param name="Ledger">The ledger.</param>
/// <param name="Rows">The settled rows, by chunk index.</param>
internal sealed record VisionGoldenRun(string Name, VisionLedgerData Ledger, IReadOnlyDictionary<int, List<VisionAnnotationRow>> Rows);
