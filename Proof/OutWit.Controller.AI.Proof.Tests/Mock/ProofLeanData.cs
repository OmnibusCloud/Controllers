using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What the tests of the category Lean need and the repository does not hold: the Lean of the
/// check profile, which <c>Lean/Real/get.sh</c> puts on the build server and names by two
/// variables (the toolchain's root, the folders of Mathlib's compiled modules), a folder to work
/// in, and how many items run at once. Without the toolchain a test is ignored on a developer's
/// machine and fails on the build server.
/// </summary>
internal static class ProofLeanData
{
    #region Constants

    /// <summary>The toolchain's root folder.</summary>
    public const string ROOT_VARIABLE = "PROOF_LEAN_ROOT";

    /// <summary>The folders of the profile's compiled modules, with the platform's separator.</summary>
    public const string PATH_VARIABLE = "PROOF_LEAN_PATH";

    /// <summary>The folder the tests work in: the controller's module is built there, and every item has a folder there.</summary>
    public const string WORK_VARIABLE = "PROOF_LEAN_WORK";

    /// <summary>How many items run at once.</summary>
    public const string DEGREE_VARIABLE = "PROOF_LEAN_DEGREE";

    /// <summary>How many of the golden items run (in their mixed order); none: all.</summary>
    public const string LIMIT_VARIABLE = "PROOF_LEAN_LIMIT";

    /// <summary>Where the golden run writes a row for each item, for the comparison of the platforms.</summary>
    public const string ROWS_VARIABLE = "PROOF_LEAN_ROWS";

    /// <summary>The hard cap of an item, in seconds; none: <see cref="DEFAULT_HARD_CAP"/>.</summary>
    public const string HARD_CAP_VARIABLE = "PROOF_LEAN_HARD_CAP";

    /// <summary>The read-eval-print loop built against the toolchain, which a pooled process runs.</summary>
    public const string REPL_VARIABLE = "PROOF_LEAN_REPL";

    /// <summary>Where the golden run of the pool writes a row for each item.</summary>
    public const string POOL_ROWS_VARIABLE = "PROOF_LEAN_POOL_ROWS";

    /// <summary>Where the tests of the loop's forms write the answers the loop gave, for the fixtures.</summary>
    public const string ANSWERS_VARIABLE = "PROOF_LEAN_REPL_ANSWERS";

    /// <summary>Mathlib's checkout: the profile's own folder.</summary>
    public const string MATHLIB_VARIABLE = "PROOF_LEAN_MATHLIB";

    /// <summary>Where the golden run of the challenges writes a row for each challenge key.</summary>
    public const string CHALLENGE_ROWS_VARIABLE = "PROOF_LEAN_CHALLENGE_ROWS";

    /// <summary>Which part of the golden items runs, as <c>part/parts</c> (<c>1/2</c>: every other item of the mixed order from the first); none: all.</summary>
    public const string SHARD_VARIABLE = "PROOF_LEAN_SHARD";

    /// <summary>Set to 1 on a machine that holds the profile only by paging: its processes run all the same, as many at once as <see cref="DEGREE_VARIABLE"/> says.</summary>
    public const string PAGED_VARIABLE = "PROOF_LEAN_PAGED";

    /// <summary>The hard cap of an item of the tests: well above the heaviest proof of the golden set on the slowest platform of the build server that holds the profile in memory.</summary>
    public static readonly TimeSpan DEFAULT_HARD_CAP = TimeSpan.FromSeconds(120);

    #endregion

    #region Fields

    private static readonly object LOCK = new();
    private static readonly ProofDegreeAdmission PAGED = ProofDegreeFake.Roomy();
    private static ProofLeanPreludeBuild? m_build;

    #endregion

    #region Functions

    /// <summary>
    /// The profile's Lean as the build server put it there. Ignores the calling test when it is
    /// not (fails it on the build server).
    /// </summary>
    /// <returns>The toolchain and the profile's search path, without the controller's own module.</returns>
    public static ProofLeanSetup RequireProfile()
    {
        var root = Environment.GetEnvironmentVariable(ROOT_VARIABLE);
        var search = Environment.GetEnvironmentVariable(PATH_VARIABLE);
        if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(search) || !Directory.Exists(root))
        {
            var message = $"The Lean of the profile is not on this machine ({ROOT_VARIABLE}, {PATH_VARIABLE}): Lean/Real/get.sh puts it there on the build server.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        return new ProofLeanSetup
        {
            Root = root!,
            SearchPath = search!.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries),
            Profile = Environment.GetEnvironmentVariable(MATHLIB_VARIABLE) ?? ""
        };
    }

    /// <summary>
    /// The setup with the read-eval-print loop the build server built against the toolchain.
    /// Ignores the calling test when the loop is not there (fails it on the build server).
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <returns>The same, with the loop.</returns>
    public static ProofLeanSetup RequireRepl(ProofLeanSetup setup)
    {
        var repl = Environment.GetEnvironmentVariable(REPL_VARIABLE);
        if (string.IsNullOrEmpty(repl) || !File.Exists(repl))
        {
            var message = $"The read-eval-print loop is not on this machine ({REPL_VARIABLE}): Lean/Real/get.sh builds it on the build server.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        return new ProofLeanSetup { Root = setup.Root, SearchPath = setup.SearchPath, Profile = setup.Profile, Repl = repl! };
    }

    /// <summary>The folder the tests work in, made when it is not there.</summary>
    /// <returns>The folder.</returns>
    public static string Work()
    {
        var folder = Environment.GetEnvironmentVariable(WORK_VARIABLE) is { Length: > 0 } named ? named : Path.Combine(Path.GetTempPath(), "proof-lean-work");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>How many items run at once: the variable's number, else one.</summary>
    /// <returns>The degree.</returns>
    public static int Degree()
    {
        return int.TryParse(Environment.GetEnvironmentVariable(DEGREE_VARIABLE), out var degree) && degree > 0 ? degree : 1;
    }

    /// <summary>
    /// The admission the programs take their shares from. A node would refuse the profile on a machine without the memory for
    /// it, and so would the tests; with <see cref="PAGED_VARIABLE"/> nothing is refused, and the items' caps must be long.
    /// </summary>
    /// <returns>The admission; null: the machine's own, as a node has it.</returns>
    public static ProofDegreeAdmission? Admission()
    {
        return Environment.GetEnvironmentVariable(PAGED_VARIABLE) == "1" ? PAGED : null;
    }

    /// <summary>The hard cap of an item: the variable's seconds, else <see cref="DEFAULT_HARD_CAP"/> (a machine that holds the profile only by paging needs more).</summary>
    /// <returns>The cap.</returns>
    public static TimeSpan HardCap()
    {
        return int.TryParse(Environment.GetEnvironmentVariable(HARD_CAP_VARIABLE), out var seconds) && seconds > 0 ? TimeSpan.FromSeconds(seconds) : DEFAULT_HARD_CAP;
    }

    /// <summary>How many golden items run: the variable's number, else all.</summary>
    /// <returns>The limit; 0: all.</returns>
    public static int Limit()
    {
        return int.TryParse(Environment.GetEnvironmentVariable(LIMIT_VARIABLE), out var limit) && limit > 0 ? limit : 0;
    }

    /// <summary>Which part of the golden items runs: the variable's <c>part/parts</c>, else the one part of one.</summary>
    /// <returns>The part, from 1, and how many parts there are.</returns>
    public static (int Part, int Parts) Shard()
    {
        var text = Environment.GetEnvironmentVariable(SHARD_VARIABLE) ?? "";
        var slash = text.IndexOf('/');
        return slash > 0 && int.TryParse(text[..slash], out var part) && int.TryParse(text[(slash + 1)..], out var parts) && parts >= 1 && part >= 1 && part <= parts
            ? (part, parts)
            : (1, 1);
    }

    /// <summary>
    /// Builds the controller's own module into the work folder, once a run of the tests (the
    /// compiled module of a build is mapped by every Lean process after it), and the setup that
    /// has it on the search path, after the profile's folders.
    /// </summary>
    /// <param name="profile">The profile's toolchain and search path.</param>
    /// <param name="build">The build.</param>
    /// <returns>The setup items run with.</returns>
    public static ProofLeanSetup WithPrelude(ProofLeanSetup profile, out ProofLeanPreludeBuild build)
    {
        var folder = Path.Combine(Work(), "prelude");
        lock (LOCK)
            build = m_build ??= ProofLeanPrelude.Build(profile, folder);

        return profile.Searching(folder);
    }

    #endregion
}
