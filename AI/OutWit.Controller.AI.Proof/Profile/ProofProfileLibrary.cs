namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A profile's library, pinned: the archive of Mathlib's compiled files, and the environment it
/// unpacks to. The environment's list of files is the profile's manifest, and the list's SHA-256
/// is the profile's identity.
/// </summary>
internal sealed class ProofProfileLibrary
{
    #region Constants

    /// <summary>The archive's entry that holds the manifest.</summary>
    public const string MANIFEST = "manifest.tsv";

    /// <summary>The archive's entry that holds Mathlib's licence.</summary>
    public const string LICENCE = "LICENSE";

    /// <summary>The archive's entry that holds the notices.</summary>
    public const string NOTICES = "THIRD-PARTY-NOTICES.txt";

    /// <summary>The archive's folder of compiled files, each as Mathlib's cache packs it.</summary>
    public const string PACKED_FOLDER = "ltar/";

    /// <summary>How the name of a compiled file ends, as Mathlib's cache packs it.</summary>
    public const string PACKED_SUFFIX = ".ltar";

    /// <summary>The folder of compiled modules in the environment's own build and in that of each of its packages.</summary>
    public const string MODULES = ".lake/build/lib/lean/";

    #endregion

    #region Properties

    /// <summary>The profile's id: a label, never its identity.</summary>
    public required string Id { get; init; }

    /// <summary>The archive: a plain tar.</summary>
    public required ProofProfileArchive Archive { get; init; }

    /// <summary>The environment: the files Lean reads, and the manifest that lists them.</summary>
    public required ProofProfileTree Tree { get; init; }

    /// <summary>How many packed files the archive holds.</summary>
    public required int Packed { get; init; }

    /// <summary>The bytes of everything the packed files unpack to, with what Lean does not read.</summary>
    public required long UnpackedBytes { get; init; }

    /// <summary>How many packed files one run of the toolchain's program unpacks: their names fit the longest command line of Windows.</summary>
    public int Batch { get; init; } = 512;

    #endregion
}
