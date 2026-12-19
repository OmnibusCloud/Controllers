using OutWit.Controller.Testing;

namespace OutWit.Controller.Simulation.Schwarz.Tests.Utils;

/// <summary>
/// What the tests run: the bundled script and the modules the build has staged. Either of them
/// missing is an error and not a reason to skip.
/// </summary>
internal static class SimulationTestPaths
{
    #region Functions

    /// <summary>The bundled script.</summary>
    /// <returns>Its text.</returns>
    public static string ReadScript()
    {
        return File.ReadAllText(RepositoryFiles.PathOf("Schwarz", "OutWit.Controller.Simulation.Schwarz", "Scripts", "SchwarzSolve.wit"));
    }

    /// <summary>The folder of the modules the script needs.</summary>
    /// <returns>The folder.</returns>
    public static string ControllersPath()
    {
        return StagedModules.PathWith("schwarz.module", "parareal.module", "variables.module", "grid.module", "special.module");
    }

    #endregion
}
