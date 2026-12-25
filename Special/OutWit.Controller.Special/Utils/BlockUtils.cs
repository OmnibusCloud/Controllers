using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Utils
{
    /// <summary>
    /// What the activities with a block of their own have in common.
    /// </summary>
    internal static class BlockUtils
    {
        #region Functions

        /// <summary>
        /// Says whether a block has to be left: an activity in it asked the loop around to stop or
        /// to go to its next pass.
        /// </summary>
        /// <param name="me">The status of the loop's pass; null outside of a loop.</param>
        /// <returns>True when nothing more of the block may run.</returns>
        public static bool LeavesBlock(this IWitActivityStatus? me)
        {
            return me?.ShouldBreak == true || me?.ShouldContinue == true;
        }

        /// <summary>
        /// Adds the status of an activity that ran in a loop, unless it completed. A status that says
        /// nothing would be held until the job ends, one for each activity of each pass.
        /// </summary>
        /// <param name="me">The status of the loop.</param>
        /// <param name="child">The status of the activity.</param>
        public static void AddOfLoop(this WitProcessingStatus me, IWitProcessingStatus child)
        {
            if (child.Result != WitProcessingResult.Completed)
                me.AddChild(child);
        }

        #endregion
    }
}
