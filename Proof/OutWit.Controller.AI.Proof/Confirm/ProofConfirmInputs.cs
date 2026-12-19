using System.Globalization;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// Holds a confirmation's inputs to what their records state before the comparator reads them. A
/// difference is a refusal of the input, never a verdict on the proof:
/// <list type="number">
/// <item>the challenge's export must have been made for this challenge under this policy (its key),
/// else the pair is not one package's (<c>package_mismatch</c>);</item>
/// <item>the challenge's export must be there (<c>package_unreadable</c>) with the size and SHA-256
/// its maker stated (<c>package_hash_mismatch</c>);</item>
/// <item>the candidate's export must be there (<c>package_unreadable</c>), of the size its row states
/// (<c>export_size_mismatch</c>), of the SHA-256 its row states (<c>export_digest_mismatch</c>), and
/// it must pass the structural pre-check with the theorem declared (the pre-check's code): the
/// comparator reads what a checker returned, and a kernel accepts what is there.</item>
/// </list>
/// The sizes are compared before a byte is read, so no file is read past what its record states.
/// </summary>
internal static class ProofConfirmInputs
{
    #region Constants

    private const int CHUNK = 1 << 20;

    #endregion

    #region Functions

    /// <summary>
    /// Checks a confirmation's inputs.
    /// </summary>
    /// <param name="request">The confirmation.</param>
    /// <param name="token">Cancels the reading.</param>
    /// <returns>The refusal's code and sentence, both empty when the inputs were taken; the digests as read, empty where a file was not read whole.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <exception cref="OperationCanceledException">The reading was cancelled.</exception>
    public static (string Code, string Reason, string SolutionSha256, string ChallengeSha256) Check(ProofConfirmRequest request, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.Equals(request.ChallengeExportKey, request.Policy.ChallengeExportKey(request.ChallengeKey), StringComparison.Ordinal))
            return (ProofResultWords.PACKAGE_MISMATCH, "the challenge's export was made for another challenge or another axiom policy", "", "");

        var challenge = Read(request.Challenge, token);
        if (challenge.Bytes < 0)
            return (ProofResultWords.PACKAGE_UNREADABLE, "the challenge's export cannot be read", "", "");

        if (challenge.Sha256 == null || !string.Equals(challenge.Sha256, request.Challenge.Sha256, StringComparison.Ordinal))
            return (ProofResultWords.PACKAGE_HASH_MISMATCH, Differs("the challenge's export", challenge.Bytes, request.Challenge.Bytes), "", challenge.Sha256 ?? "");

        var solution = Read(request.Solution, token);
        if (solution.Bytes < 0)
            return (ProofResultWords.PACKAGE_UNREADABLE, "the candidate's export cannot be read", "", challenge.Sha256);

        if (solution.Bytes != request.Solution.Bytes)
            return (ProofRunRefusals.EXPORT_SIZE_MISMATCH, Differs("the candidate's export", solution.Bytes, request.Solution.Bytes), "", challenge.Sha256);

        if (solution.Sha256 == null)
            return (ProofResultWords.PACKAGE_UNREADABLE, "the candidate's export cannot be read", "", challenge.Sha256);

        if (!string.Equals(solution.Sha256, request.Solution.Sha256, StringComparison.Ordinal))
            return (ProofRunRefusals.EXPORT_DIGEST_MISMATCH, "the candidate's export is not the SHA-256 its row states", solution.Sha256, challenge.Sha256);

        var precheck = Precheck(request, token);
        if (precheck == null)
            return (ProofResultWords.PACKAGE_UNREADABLE, "the candidate's export cannot be read", solution.Sha256, challenge.Sha256);

        if (!precheck.IsAccepted)
        {
            var reason = string.Create(CultureInfo.InvariantCulture, $"the pre-check refused the candidate's export: {precheck.Verdict} at line {precheck.Line}");
            return (precheck.Verdict, reason, solution.Sha256, challenge.Sha256);
        }

        return ("", "", solution.Sha256, challenge.Sha256);
    }

    #endregion

    #region Tools

    /// <summary>
    /// The file's size and, when it is the size its record states, its SHA-256: a size of -1 and no
    /// digest when the file cannot be read; the size and no digest when it is not the stated one.
    /// </summary>
    private static (long Bytes, string? Sha256) Read(ProofConfirmExport export, CancellationToken token)
    {
        try
        {
            var bytes = new FileInfo(export.Path).Length;
            if (bytes != export.Bytes)
                return (bytes, null);

            using var stream = new FileStream(export.Path, FileMode.Open, FileAccess.Read, FileShare.Read, CHUNK);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[CHUNK];
            long read = 0;
            int count;
            while (read < bytes && (count = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, bytes - read))) > 0)
            {
                token.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, count);
                read += count;
            }

            return read == bytes ? (bytes, Convert.ToHexStringLower(hash.GetHashAndReset())) : (read, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (-1, null);
        }
    }

    /// <summary>The pre-check of the candidate's export, the theorem held to be declared; null when the file cannot be read.</summary>
    private static ProofExportCheckData? Precheck(ProofConfirmRequest request, CancellationToken token)
    {
        try
        {
            using var stream = new FileStream(request.Solution.Path, FileMode.Open, FileAccess.Read, FileShare.Read, CHUNK);
            var expectations = new ProofExportExpectations { Lean = request.Lean, Theorems = [request.Theorem], Bytes = request.Solution.Bytes };
            return ProofExportPrecheck.Check(stream, expectations, cancellation: token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string Differs(string what, long read, long stated)
    {
        return read == stated
            ? $"{what} is not the SHA-256 its record states"
            : string.Create(CultureInfo.InvariantCulture, $"{what} has {read} bytes, its record states {stated}");
    }

    #endregion
}
