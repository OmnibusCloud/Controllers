using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The platforms a toolchain is pinned for, as runtime identifiers.
/// </summary>
internal static class ProofProfilePlatforms
{
    #region Constants

    /// <summary>Linux on x64.</summary>
    public const string LINUX_X64 = "linux-x64";

    /// <summary>Windows on x64.</summary>
    public const string WIN_X64 = "win-x64";

    /// <summary>macOS on Apple silicon.</summary>
    public const string OSX_ARM64 = "osx-arm64";

    #endregion

    #region Properties

    /// <summary>The platform this process runs on: the system and the processor the process itself is built for.</summary>
    public static string Current { get; } =
        (OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsLinux() ? "linux" : "other")
        + "-" + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    #endregion
}
