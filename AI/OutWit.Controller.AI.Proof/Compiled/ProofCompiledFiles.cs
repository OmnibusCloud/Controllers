using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// The files a compiled form's archive must hold, as its manifest lists them: of each module its <c>.olean</c>, and
/// its <c>.olean.server</c>, <c>.olean.private</c> and <c>.ir</c> where the manifest names a digest of one, each at
/// its module's path below a folder of compiled modules (<c>A/B/C.olean</c> for the module <c>A.B.C</c>), with the
/// SHA-256 the manifest gives it. A manifest whose modules cannot be such files (a name that is no file's on every
/// platform, a module twice, two modules of one file on a system that does not tell case apart, a digest that is
/// none, past the bounds) is refused with the reason in words.
/// </summary>
internal sealed class ProofCompiledFiles
{
    #region Constants

    /// <summary>The endings of a compiled module's files, by the manifest's field.</summary>
    public static readonly IReadOnlyList<(string Field, string Ending)> ENDINGS =
        [("olean", ".olean"), ("olean_server", ".olean.server"), ("olean_private", ".olean.private"), ("ir", ".ir")];

    #endregion

    #region Constructors

    private ProofCompiledFiles(Dictionary<string, string> digests, IReadOnlyList<string> modules)
    {
        Digests = digests;
        Paths = digests.Keys.ToHashSet(StringComparer.Ordinal);
        Modules = modules;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The files of a manifest's modules.
    /// </summary>
    /// <param name="modules">The modules, as the manifest lists them.</param>
    /// <param name="problem">Why they are refused, in words; null when they are taken.</param>
    /// <returns>The files; null when they are refused.</returns>
    /// <exception cref="ArgumentNullException">The modules are null.</exception>
    public static ProofCompiledFiles? Of(IReadOnlyList<ProofReplayManifestModuleData> modules, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(modules);

        problem = null;
        if (modules.Count is < 1 or > ProofInputLimits.COMPILED_MODULES)
        {
            problem = $"the manifest lists {modules.Count} modules; a compiled form has 1 to {ProofInputLimits.COMPILED_MODULES}";
            return null;
        }

        var digests = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var module in modules)
        {
            if (module?.Olean is null)
            {
                problem = "a module of the manifest has no .olean";
                return null;
            }

            foreach (var (field, ending) in ENDINGS)
            {
                var digest = Digest(module, field);
                if (digest is null)
                    continue;

                var path = PathOf(module.Module, ending);
                if (path is null || !ProofPackageCodec.IsDigest(digest))
                {
                    problem = $"the module {ProofCompiledRefusal.Shown(module.Module)} is no file's name, or names no digest of its {field}";
                    return null;
                }

                if (!digests.TryAdd(path, digest))
                {
                    problem = $"the manifest lists the file {ProofCompiledRefusal.Shown(path)} twice, or twice but for the case of its letters";
                    return null;
                }
            }
        }

        return new ProofCompiledFiles(digests, [.. modules.Select(module => module.Module)]);
    }

    /// <summary>The path of a module's file below a folder of compiled modules; null when the module's name is no file's.</summary>
    /// <param name="module">The module, as Lean names it.</param>
    /// <param name="ending">The file's ending.</param>
    /// <returns>The path, with forward slashes.</returns>
    public static string? PathOf(string module, string ending)
    {
        if (string.IsNullOrEmpty(module) || module.Split('.').Any(part => part.Length == 0))
            return null;

        var path = module.Replace('.', '/') + ending;
        return ProofProfileNames.Refusal(path) == null ? path : null;
    }

    #endregion

    #region Tools

    private static string? Digest(ProofReplayManifestModuleData module, string field)
    {
        return field switch
        {
            "olean" => module.Olean,
            "olean_server" => module.OleanServer,
            "olean_private" => module.OleanPrivate,
            _ => module.Ir
        };
    }

    #endregion

    #region Properties

    /// <summary>The SHA-256 of every file the archive must hold, by its path; paths are compared without regard to case.</summary>
    public IReadOnlyDictionary<string, string> Digests { get; }

    /// <summary>The paths of the files, exactly as the manifest makes them.</summary>
    public IReadOnlySet<string> Paths { get; }

    /// <summary>The modules, in the manifest's order.</summary>
    public IReadOnlyList<string> Modules { get; }

    #endregion
}
