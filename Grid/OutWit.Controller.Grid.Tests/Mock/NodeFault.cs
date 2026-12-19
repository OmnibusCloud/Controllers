namespace OutWit.Controller.Grid.Tests.Mock
{
    /// <summary>What becomes of a call to a node.</summary>
    public enum NodeFault
    {
        /// <summary>The node does the work.</summary>
        None,

        /// <summary>The node answers that the work failed.</summary>
        Fails,

        /// <summary>The node answers that the work was cancelled, though nobody cancelled the job.</summary>
        AnswersCancelled,

        /// <summary>The call throws, as it does when a line is lost.</summary>
        Throws,

        /// <summary>The call throws the exception of a request that ran out of time, which is also the exception of a cancel.</summary>
        TimesOut
    }
}
