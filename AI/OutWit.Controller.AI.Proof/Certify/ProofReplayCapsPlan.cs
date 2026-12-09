using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The caps of a <c>replay</c>'s verifications as the host resolves them, by the node's own rules so that the host and
/// a node never compute two different caps: the full stage's by <see cref="ProofReplayCaps"/> from the verified sizes of
/// the solution's and the challenge's exports, a job's own caps (<c>memory_cap_mb</c>, <c>wall_cap_min</c>) in their
/// place when it gives them; the compiled form's export by the share its exporter asks of a machine
/// (<see cref="ProofCompiledExportRequest.ShareOf"/>) and the copy's wall-clock cap. At the preflight a cap that depends
/// on an export not made yet is <c>pending_artifacts</c>; before dispatch every cap is resolved, and one past the
/// ceilings is the refusal <c>cap_over_ceiling</c>, never cut down.
/// </summary>
internal static class ProofReplayCapsPlan
{
    #region Functions

    /// <summary>Whether a manifest's revision is the <c>check</c> profile's: its Lean, its build and its Mathlib commit.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>True when the pinned profile serves it.</returns>
    public static bool IsPinned(ProofReplayManifestData manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        return manifest.Lean == ProofProfilePins.LEAN_VERSION && manifest.LeanGithash == ProofProfilePins.LEAN_GITHASH && manifest.Mathlib == ProofProfilePins.MATHLIB_COMMIT;
    }

    /// <summary>
    /// The caps a preflight states: <c>kernel</c>'s resolved from the export the manifest states (export form);
    /// <c>compare</c>'s pending its challenge's export unless the job gives its own memory cap; in the compiled form both
    /// pending the export made from the files unless the job gives both caps, and the export's share resolved from the
    /// archive's size.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="options">The options as a run uses them.</param>
    /// <returns>The caps, one a verification.</returns>
    public static List<ProofCapData> Preflight(ProofReplayManifestData manifest, ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(options);

        var caps = new List<ProofCapData>();
        var exportBytes = manifest.Export?.Bytes;
        if (manifest.Compiled is { } compiled)
        {
            var wall = options.WallCapMinutes > 0 ? options.WallCapMinutes * 60L : (long)ProofCompiledTask<ProofCompiledExportData>.DEFAULT_WALL_CAP.TotalSeconds;
            caps.Add(Resolved(ProofCapVerification.ExportCompiled, Math.Max(ProofCompiledExportRequest.DEFAULT_SHARE, ProofCompiledExportRequest.ShareOf(compiled.BlobBytes)), wall));
        }

        if (options.Stages == ProofStages.Fast)
            return caps;

        foreach (var verification in new[] { ProofCapVerification.Compare, ProofCapVerification.Kernel })
        {
            var known = exportBytes is { } bytes && (verification == ProofCapVerification.Kernel || options.MemoryCapMb > 0);
            var whole = options.MemoryCapMb > 0 && options.WallCapMinutes > 0;
            if (!known && !whole)
            {
                caps.Add(new ProofCapData { Verification = verification, State = ProofCapState.PendingArtifacts });
                continue;
            }

            var full = Full(Word(verification), exportBytes ?? 0, 0, options);
            caps.Add(Resolved(verification, full.MemoryBytes, full.WallSeconds));
        }

        return caps;
    }

    /// <summary>The caps one verification of the full stage runs under: the job's own where it gives them, else the rule's from the exports' sizes.</summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <param name="exportBytes">The solution's export, decompressed.</param>
    /// <param name="challengeBytes">The challenge's export, decompressed.</param>
    /// <param name="options">The options as a run uses them.</param>
    /// <returns>The caps, which may pass the ceilings.</returns>
    public static ProofCapsData Full(string verification, long exportBytes, long challengeBytes, ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var rule = ProofReplayCaps.Of(verification, exportBytes, challengeBytes);
        return new ProofCapsData
        {
            MemoryBytes = options.MemoryCapMb > 0 ? (long)options.MemoryCapMb << 20 : rule.MemoryBytes,
            WallSeconds = options.WallCapMinutes > 0 ? options.WallCapMinutes * 60L : rule.WallSeconds
        };
    }

    /// <summary>The caps a package of the compiled form or a challenge's runs under: the job's own, or none (the controller's own).</summary>
    /// <param name="options">The options as a run uses them.</param>
    /// <returns>The caps; null when the job gives none.</returns>
    public static ProofCapsData? Own(ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.MemoryCapMb == 0 && options.WallCapMinutes == 0)
            return null;

        return new ProofCapsData { MemoryBytes = (long)options.MemoryCapMb << 20, WallSeconds = options.WallCapMinutes * 60L };
    }

    /// <summary>Whether a resolved cap is within the ceilings.</summary>
    /// <param name="cap">The cap.</param>
    /// <returns>True when it is.</returns>
    public static bool InRange(ProofCapData cap)
    {
        ArgumentNullException.ThrowIfNull(cap);

        return cap.Verification == ProofCapVerification.ExportCompiled
            ? cap.WallSeconds <= ProofReplayCaps.WALL_CEILING_SECONDS
            : ProofReplayCaps.InRange(new ProofCapsData { MemoryBytes = cap.MemoryBytes ?? 0, WallSeconds = cap.WallSeconds ?? 0 });
    }

    /// <summary>A verification's word.</summary>
    /// <param name="verification">The verification.</param>
    /// <returns>The word.</returns>
    public static string Word(ProofCapVerification verification)
    {
        return verification switch
        {
            ProofCapVerification.Profile => ProofResultWords.PROFILE,
            ProofCapVerification.ChallengeExport => ProofResultWords.CHALLENGE_EXPORT,
            ProofCapVerification.ExportCompiled => ProofResultWords.EXPORT_COMPILED,
            ProofCapVerification.Fast => ProofResultWords.FAST,
            ProofCapVerification.Compare => ProofResultWords.COMPARE,
            _ => ProofResultWords.KERNEL
        };
    }

    #endregion

    #region Tools

    private static ProofCapData Resolved(ProofCapVerification verification, long memory, long wall)
    {
        return new ProofCapData { Verification = verification, State = ProofCapState.Resolved, MemoryBytes = memory, WallSeconds = wall };
    }

    #endregion
}
