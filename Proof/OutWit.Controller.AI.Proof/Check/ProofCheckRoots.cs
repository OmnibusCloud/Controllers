using System.Runtime.InteropServices;
using System.Text;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The folders of a machine that a message of Lean's may name, each with the token that stands
/// for it in a kept message: the item's folder (<c>&lt;item&gt;</c>), the profile's folders
/// (<c>&lt;profile&gt;</c>), the toolchain's (<c>&lt;toolchain&gt;</c>), the process's home and the
/// user's real home (<c>&lt;home&gt;</c>). Each folder is known by every spelling the machine may give
/// it: as given, with its links resolved (Linux, macOS), by its long and its short name (Windows),
/// and as a <c>file:</c> address writes it; a matching ignores case and the direction of
/// separators (<see cref="ProofCheckPaths.MatchRoot"/>). The longest spelling is tried first, so a
/// folder inside another gets its own token.
/// </summary>
internal sealed class ProofCheckRoots
{
    #region Constants

    /// <summary>The token of the item's folder.</summary>
    public const string ITEM = "<item>";

    /// <summary>The token of the profile's folders.</summary>
    public const string PROFILE = "<profile>";

    /// <summary>The token of the toolchain's folder.</summary>
    public const string TOOLCHAIN = "<toolchain>";

    /// <summary>The token of a home folder: the process's own and the user's.</summary>
    public const string HOME = "<home>";

    private const int LONGEST_PATH = 32_768;

    #endregion

    #region Fields

    private readonly List<(string Spelling, string Token)> m_spellings;

    #endregion

    #region Constructors

    private ProofCheckRoots(List<(string Spelling, string Token)> spellings)
    {
        m_spellings = spellings;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The roots of a message of a Lean process of the controller.
    /// </summary>
    /// <param name="setup">The toolchain (its root), the profile (its folder and its search path).</param>
    /// <param name="item">The item's folder; empty: none.</param>
    /// <param name="home">The process's home; empty: none.</param>
    /// <returns>The roots, the user's real home among them.</returns>
    public static ProofCheckRoots For(ProofLeanSetup setup, string item, string home)
    {
        ArgumentNullException.ThrowIfNull(setup);

        return Of(item, [setup.Profile, .. setup.SearchPath], setup.Root, [home, .. UserHomes()]);
    }

    /// <summary>
    /// The roots of a message of a process the controller knows nothing of but the machine: the
    /// user's real home alone.
    /// </summary>
    /// <returns>The roots.</returns>
    public static ProofCheckRoots Machine()
    {
        return Of("", [], "", UserHomes());
    }

    /// <summary>
    /// Roots from their folders. An empty folder, a relative one and a folder that is the root of
    /// a file system are left out (a token for <c>/</c> would stand for every path).
    /// </summary>
    /// <param name="item">The item's folder.</param>
    /// <param name="profile">The profile's folders.</param>
    /// <param name="toolchain">The toolchain's folder.</param>
    /// <param name="homes">The home folders.</param>
    /// <returns>The roots.</returns>
    public static ProofCheckRoots Of(string item, IEnumerable<string> profile, string toolchain, IEnumerable<string> homes)
    {
        var tokens = new List<(string Folder, string Token)> { (item, ITEM) };
        tokens.AddRange(profile.Select(folder => (folder, PROFILE)));
        tokens.Add((toolchain, TOOLCHAIN));
        tokens.AddRange(homes.Select(folder => (folder, HOME)));

        var order = new[] { ITEM, PROFILE, TOOLCHAIN, HOME };
        var spellings = new List<(string Spelling, string Token)>();
        foreach (var (folder, token) in tokens)
        {
            foreach (var spelling in SpellingsOf(folder))
            {
                if (!spellings.Any(known => string.Equals(Canonical(known.Spelling), Canonical(spelling), StringComparison.OrdinalIgnoreCase)))
                    spellings.Add((spelling, token));
            }
        }

        // The longest first, so that a folder inside another is named by its own token; of two of one length, the item first.
        spellings.Sort((a, b) => a.Spelling.Length != b.Spelling.Length
            ? b.Spelling.Length.CompareTo(a.Spelling.Length)
            : Array.IndexOf(order, a.Token).CompareTo(Array.IndexOf(order, b.Token)));
        return new ProofCheckRoots(spellings);
    }

    #endregion

    #region Tools

    /// <summary>
    /// Every spelling of one folder, without its separators at the end; none for a folder that is
    /// not absolute in any platform's spelling, or that is the root of a file system. A folder is
    /// taken in any platform's spelling on every platform: a message names the folders of the
    /// machine that wrote it.
    /// </summary>
    private static List<string> SpellingsOf(string? folder)
    {
        var spellings = new List<string>();
        var given = folder?.Trim();
        if (string.IsNullOrEmpty(given) || !IsAbsolute(given))
            return spellings;

        foreach (var spelling in new[] { given, Resolved(given), Long(given), Short(given) })
        {
            var trimmed = spelling?.TrimEnd('/', '\\');
            if (string.IsNullOrEmpty(trimmed) || (trimmed.Length == 2 && trimmed[1] == ':') || spellings.Contains(trimmed, StringComparer.Ordinal))
                continue;

            spellings.Add(trimmed);
            var address = Address(trimmed);
            if (!string.Equals(address, trimmed, StringComparison.Ordinal))
                spellings.Add(address);
        }

        return spellings;
    }

    /// <summary>Whether a folder is absolute in some platform's spelling: a slash first, a drive letter and a separator, or two separators and a name.</summary>
    private static bool IsAbsolute(string folder)
    {
        if (folder[0] == '/')
            return true;

        if (folder.Length >= 3 && char.IsAsciiLetter(folder[0]) && folder[1] == ':' && ProofCheckPaths.IsSeparator(folder[2]))
            return true;

        return folder.Length >= 3 && ProofCheckPaths.IsSeparator(folder[0]) && ProofCheckPaths.IsSeparator(folder[1]) && !ProofCheckPaths.IsSeparator(folder[2]);
    }

    /// <summary>The homes of the user the controller runs as: the system's word for it and the variables that name it.</summary>
    private static IEnumerable<string> UserHomes()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetEnvironmentVariable("HOME") ?? "";
        yield return Environment.GetEnvironmentVariable("USERPROFILE") ?? "";
    }

    /// <summary>A folder as a <c>file:</c> address spells its parts: each escaped as a URI escapes data.</summary>
    private static string Address(string folder)
    {
        var parts = folder.Split('/', '\\');
        var text = new StringBuilder(folder.Length + 16);
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0)
                text.Append('/');

            // The drive's colon stays as it is.
            text.Append(index == 0 && parts[0].EndsWith(':') ? parts[0] : Uri.EscapeDataString(parts[index]));
        }

        return text.ToString();
    }

    /// <summary>Separators made one kind and one each, case aside: what two spellings are compared by.</summary>
    private static string Canonical(string spelling)
    {
        var text = new StringBuilder(spelling.Length);
        foreach (var character in spelling)
        {
            if (ProofCheckPaths.IsSeparator(character))
            {
                if (text.Length == 0 || text[^1] != '/')
                    text.Append('/');
            }
            else
            {
                text.Append(char.ToUpperInvariant(character));
            }
        }

        return text.ToString();
    }

    /// <summary>The folder with its links resolved (Linux, macOS: <c>/var</c> is <c>/private/var</c> there); null elsewhere or when it is not there.</summary>
    private static string? Resolved(string folder)
    {
        if (OperatingSystem.IsWindows() || folder[0] != '/')
            return null;

        try
        {
            var pointer = realpath(folder, 0);
            if (pointer == 0)
                return null;

            try
            {
                return Marshal.PtrToStringUTF8(pointer);
            }
            finally
            {
                free(pointer);
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>The folder by its long name (Windows); null elsewhere or when it is not there.</summary>
    private static string? Long(string folder)
    {
        return OperatingSystem.IsWindows() && folder[0] != '/' ? Named(folder, GetLongPathNameW) : null;
    }

    /// <summary>The folder by its short name (Windows: a user's folder as <c>NAME~1</c>); null elsewhere or when it is not there.</summary>
    private static string? Short(string folder)
    {
        return OperatingSystem.IsWindows() && folder[0] != '/' ? Named(folder, GetShortPathNameW) : null;
    }

    private static string? Named(string folder, Func<string, char[], int, int> name)
    {
        try
        {
            var buffer = new char[LONGEST_PATH];
            var length = name(folder, buffer, buffer.Length);
            return length > 0 && length < buffer.Length ? new string(buffer, 0, length) : null;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetLongPathNameW(string path, [Out] char[] buffer, int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetShortPathNameW(string path, [Out] char[] buffer, int length);

    [DllImport("libc", SetLastError = true)]
    private static extern nint realpath([MarshalAs(UnmanagedType.LPUTF8Str)] string path, nint resolved);

    [DllImport("libc")]
    private static extern void free(nint pointer);

    #endregion

    #region Properties

    /// <summary>Every spelling of every root with its token, the longest first.</summary>
    public IReadOnlyList<(string Spelling, string Token)> Spellings => m_spellings;

    #endregion
}
