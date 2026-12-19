using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// A manifest's module that the revision's library or toolchain already holds. Lean searches the library before the
/// unpacked files, and the toolchain's own modules (<c>Init</c>, <c>Std</c>, <c>Lean</c>, <c>Lake</c>) before both, so
/// for a module named like one of theirs it loads their file and never the submitted one: that module would be said
/// replayed and was not. Such a manifest is refused (<c>compiled_invalid</c>) once the profile is held, before any
/// program runs.
/// </summary>
internal static class ProofCompiledHeldModules
{
    #region Constants

    /// <summary>The refusal's sentence, before the module's name.</summary>
    public const string SENTENCE = "the manifest names a module that the revision's library or toolchain already holds, which Lean would load in place of the submitted one";

    private const string OLEAN = ".olean";

    #endregion

    #region Functions

    /// <summary>
    /// Holds a manifest's modules to the revision: none may be one whose compiled file is on the revision's search path
    /// or under the toolchain's own library.
    /// </summary>
    /// <param name="files">The manifest's files.</param>
    /// <param name="revision">The revision's Lean, as the profile holds it; the unpacked files are not on its search path.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofCompiledRefusal">A module is one the revision already holds.</exception>
    public static void Ensure(ProofCompiledFiles files, ProofLeanSetup revision)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(revision);

        if (Held(files.Modules, Roots(revision)) is { } module)
            throw new ProofCompiledRefusal(ProofCompiledWords.COMPILED_INVALID, $"{SENTENCE}: {ProofCompiledRefusal.Shown(module)}");
    }

    /// <summary>The first of some modules whose compiled file one of some folders holds.</summary>
    /// <param name="modules">The modules.</param>
    /// <param name="roots">The folders, each the root of a tree of compiled modules.</param>
    /// <returns>The module; null when none is held.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static string? Held(IEnumerable<string> modules, IReadOnlyList<string> roots)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(roots);

        foreach (var module in modules)
        {
            var below = module.Replace('.', Path.DirectorySeparatorChar) + OLEAN;
            if (roots.Any(root => File.Exists(Path.Combine(root, below))))
                return module;
        }

        return null;
    }

    /// <summary>The folders Lean finds modules in before the unpacked files: the search path and the toolchain's own library.</summary>
    /// <param name="revision">The revision's Lean.</param>
    /// <returns>The folders.</returns>
    public static IReadOnlyList<string> Roots(ProofLeanSetup revision)
    {
        ArgumentNullException.ThrowIfNull(revision);

        return [.. revision.SearchPath.Where(folder => folder.Length > 0), Path.Combine(revision.Root, "lib", "lean")];
    }

    #endregion
}
