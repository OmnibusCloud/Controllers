namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// The words of the compiled form on a node that the documents do not list yet: the refusals of an archive that is
/// not what its manifest lists, and the steps a copy of <c>Proof.ExportCompiled</c> is measured by.
/// </summary>
internal static class ProofCompiledWords
{
    #region Constants

    /// <summary>
    /// The archive cannot be taken as it is made: not a zip, an entry of a name refused (an absolute path, <c>..</c>,
    /// a character a file name cannot have), a link, an entry twice, past the bounds, a compression a node does not read.
    /// </summary>
    public const string COMPILED_INVALID = "compiled_invalid";

    /// <summary>The archive is not what its manifest lists: a file the manifest does not list, a listed file missing, a file of another SHA-256.</summary>
    public const string COMPILED_MISMATCH = "compiled_mismatch";

    /// <summary>A step: the archive unpacked and every file held to its digest.</summary>
    public const string STEP_UNPACK = "unpack";

    /// <summary>A step: the export made from the files.</summary>
    public const string STEP_EXPORT = "export";

    /// <summary>A step: the structural pre-check of the export.</summary>
    public const string STEP_PRECHECK = "precheck";

    /// <summary>A step: the statement check without kernels.</summary>
    public const string STEP_CHECK = "check";

    /// <summary>A step: the export packed for its way.</summary>
    public const string STEP_PACK = "pack";

    #endregion
}
