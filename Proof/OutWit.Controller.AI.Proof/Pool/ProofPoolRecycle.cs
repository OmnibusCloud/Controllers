namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// Why a pooled process that had not failed was ended between two items.
/// </summary>
internal enum ProofPoolRecycle
{
    /// <summary>It answered as many items as the recycling rule allows.</summary>
    Items,

    /// <summary>Its own memory grew past the recycling rule's bound above its import.</summary>
    Growth,

    /// <summary>The next item has another header than the one it imported.</summary>
    Header,

    /// <summary>It had ended between two items, by itself or from outside.</summary>
    Ended,

    /// <summary>The next item runs in a fresh process, which takes the place's share of the machine.</summary>
    Fresh
}
