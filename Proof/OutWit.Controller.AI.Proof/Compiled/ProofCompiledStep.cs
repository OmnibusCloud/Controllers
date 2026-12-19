namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// What one step of a copy of the compiled form cost: its seconds and the peak memory of its process tree (0 for a
/// step that runs in the controller's own process).
/// </summary>
/// <param name="Step">The step, a word of <see cref="ProofCompiledWords"/>.</param>
/// <param name="Seconds">Its wall-clock seconds.</param>
/// <param name="PeakBytes">The peak memory of its process tree, as the platform measures it; 0 when it started none.</param>
internal sealed record ProofCompiledStep(string Step, double Seconds, long PeakBytes);
