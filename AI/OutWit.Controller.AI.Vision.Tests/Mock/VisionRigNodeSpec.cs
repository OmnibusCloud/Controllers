namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// One node of the rig: the platform it renders as, and what it does with the chunks it is given (one of
/// <see cref="VisionRigBehaviours"/>), for its first <see cref="Times"/> answers, or only for its first answer of each
/// chunk; then it is honest.
/// </summary>
internal sealed class VisionRigNodeSpec
{
    #region Functions

    /// <summary>An honest node of a platform.</summary>
    /// <param name="platform">The platform.</param>
    /// <returns>The node.</returns>
    public static VisionRigNodeSpec Honest(int platform = 0)
    {
        return new VisionRigNodeSpec { Platform = platform };
    }

    #endregion

    #region Properties

    /// <summary>The platform it renders as: 0, 1 or 2.</summary>
    public int Platform { get; init; }

    /// <summary>What it does: one of <see cref="VisionRigBehaviours"/>.</summary>
    public string Behaviour { get; init; } = VisionRigBehaviours.HONEST;

    /// <summary>For how many of its answers it does it.</summary>
    public int Times { get; init; } = int.MaxValue;

    /// <summary>Whether it does it only for its first answer of each chunk.</summary>
    public bool FirstPerChunk { get; init; }

    #endregion
}
