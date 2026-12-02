using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// How a program ended, as the controller read it: the exit code or the signal, and the program's last
/// message, normalised (known roots replaced by tokens, other absolute paths cut to their last part)
/// and cut to 1,024 characters. There only when a program ended by itself or by a signal: a copy whose
/// program never started has none.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofEndingData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofEndingData other)
            return false;

        return ExitCode.Is(other.ExitCode)
               && Signal.Is(other.Signal)
               && Message.Is(other.Message);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofEndingData Clone()
    {
        return new ProofEndingData
        {
            ExitCode = ExitCode,
            Signal = Signal,
            Message = Message
        };
    }

    #endregion

    #region Properties

    /// <summary>The exit code (on Windows also an exception code); null when a signal ended the program.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int? ExitCode { get; set; }

    /// <summary>The signal that ended the program (Linux, macOS); null when it exited.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int? Signal { get; set; }

    /// <summary>The program's last message, normalised, at most 1,024 characters.</summary>
    [MemoryPackOrder(2)]
    public string Message { get; set; } = "";

    #endregion
}
