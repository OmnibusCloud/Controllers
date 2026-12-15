namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Runs Blender with a command line and waits for it to end: what <see cref="BlenderProcess.RunAsync"/> does
/// for a render, as a value, so that a render's decisions can be held without a Blender.
/// </summary>
/// <param name="args">The command line.</param>
/// <param name="cancellationToken">Cancels the run.</param>
/// <returns>The exit code and the whole standard output and error.</returns>
internal delegate Task<(int ExitCode, string Stdout, string Stderr)> BlenderCall(string args, CancellationToken cancellationToken);
