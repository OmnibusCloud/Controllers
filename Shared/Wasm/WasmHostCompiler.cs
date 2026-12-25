using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WasmEngine = Wasmtime.Engine;
using WasmModule = Wasmtime.Module;

namespace OutWit.Controller.AI.Wasm;

/// <summary>
/// Compiles the modules of a host on an engine of their own and hands the machine code over to the
/// host's. An engine keeps the working memory of its compiler for the next compile and gives it back
/// only when it is disposed, and that is many times the code: for the 75 MB compiler of C some 1.8 GB
/// beside 450 MB of code, held for as long as the process lives. The compiling engine is made when the
/// first module of a lot is compiled and goes when the last lot has ended.
/// <para>
/// It has the settings of the host's engine, so the code is the same to the byte, and so are the traps,
/// the fuel and the answers. The engine that takes the code over does not check the trap mode or the
/// exceptions proposal: the maker of the compiling engine has to be the host's own.
/// </para>
/// </summary>
internal sealed class WasmHostCompiler
{
    #region Constants

    // From this size on what the compile left behind is given back to the system at once. As a rule such a
    // module is one of a controller's own, compiled once for the life of the process.
    private const int LARGE_CODE_BYTES = 8 << 20;

    #endregion

    #region Fields

    private readonly WasmEngine m_target;
    private readonly Func<WasmEngine> m_makeEngine;
    private readonly object m_lock = new();
    private WasmEngine? m_engine;
    private int m_lots;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates a compiler; no engine is made yet.
    /// </summary>
    /// <param name="target">The engine the modules are for.</param>
    /// <param name="makeEngine">Makes an engine with the target's settings, the trap mode included.</param>
    public WasmHostCompiler(WasmEngine target, Func<WasmEngine> makeEngine)
    {
        m_target = target;
        m_makeEngine = makeEngine;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Compiles a module; from any thread, several at once. Outside a lot it is a lot of its own.
    /// </summary>
    /// <param name="name">The module's name.</param>
    /// <param name="bytes">The module.</param>
    /// <returns>The module, its code owned by the target engine.</returns>
    /// <exception cref="Wasmtime.WasmtimeException">The module does not compile.</exception>
    public WasmModule Compile(string name, byte[] bytes)
    {
        int codeBytes;
        WasmModule module;
        using (Enter())
            (module, codeBytes) = TakeOver(name, bytes);

        if (codeBytes >= LARGE_CODE_BYTES)
            GiveBack();

        return module;
    }

    /// <summary>
    /// Begins a lot: the modules compiled until it ends share one compiling engine.
    /// </summary>
    /// <returns>The lot; dispose it when the modules are compiled.</returns>
    public IDisposable Enter()
    {
        lock (m_lock)
            m_lots++;

        return new Lot(this);
    }

    private void Leave()
    {
        WasmEngine? done = null;
        lock (m_lock)
        {
            if (--m_lots > 0)
                return;

            (done, m_engine) = (m_engine, null);
        }

        done?.Dispose();
    }

    private WasmEngine Engine()
    {
        lock (m_lock)
            return m_engine ??= m_makeEngine();
    }

    /// <summary>
    /// The copy of the code that was handed over would lie in the large object heap until a full collection
    /// comes, in an idle node for hours; and the C library of Linux keeps what was freed for its next caller.
    /// </summary>
    private static void GiveBack()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        if (!OperatingSystem.IsLinux())
            return;

        try
        {
            MallocTrim(0);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Another C library than glibc: it has no such call, and nothing depends on it.
        }
    }

    [DllImport("libc", EntryPoint = "malloc_trim")]
    private static extern int MallocTrim(nuint pad);

    // A method of its own, so that nothing on the stack holds the copy when it is to be collected.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (WasmModule Module, int CodeBytes) TakeOver(string name, byte[] bytes)
    {
        using var compiled = WasmModule.FromBytes(Engine(), name, bytes);
        var code = compiled.Serialize();
        return (WasmModule.Deserialize(m_target, name, code), code.Length);
    }

    #endregion

    #region Properties

    /// <summary>Whether a compiling engine is alive: only while a lot is under way.</summary>
    public bool HasEngine
    {
        get
        {
            lock (m_lock)
                return m_engine != null;
        }
    }

    #endregion

    #region Nested Types

    /// <summary>One lot; its end counts once.</summary>
    private sealed class Lot : IDisposable
    {
        private WasmHostCompiler? m_compiler;

        public Lot(WasmHostCompiler compiler)
        {
            m_compiler = compiler;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref m_compiler, null)?.Leave();
        }
    }

    #endregion
}
