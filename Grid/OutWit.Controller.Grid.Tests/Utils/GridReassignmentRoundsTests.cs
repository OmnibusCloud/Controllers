using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Controller.Grid.Model;
using OutWit.Controller.Grid.Utils;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;
using static OutWit.Controller.Grid.Tests.Mock.GridTestTasks;

namespace OutWit.Controller.Grid.Tests.Utils
{
    /// <summary>
    /// What happens between two rounds of a call: what is said about the copies that have no machine
    /// left, and that no round begins after a cancel.
    /// </summary>
    [TestFixture]
    public class GridReassignmentRoundsTests
    {
        #region Tools

        private static GridReassignment.GroupProcessResult Failed(WitGridTaskGroup group)
        {
            return new GridReassignment.GroupProcessResult(false, new WitProcessingStatus(group.Node.NodeId, Guid.Empty).Failed(TimeSpan.Zero, "lost"), Array.Empty<IWitVariable>());
        }

        private static GridReassignment.GroupProcessResult Completed(WitGridTaskGroup group)
        {
            return new GridReassignment.GroupProcessResult(true, new WitProcessingStatus(group.Node.NodeId, Guid.Empty).Completed(TimeSpan.Zero), Array.Empty<IWitVariable>());
        }

        #endregion

        #region Dropped Copies Tests

        [Test]
        public async Task TheCopiesWithoutAMachineAreReportedInOneLineTest()
        {
            // Three machines, every item twice, two machines lost: there was a line for every copy.
            const int ITEMS = 100;

            var healthy = Node(10);
            var nodes = new[] { healthy, Node(20), Node(20) };
            var tasks = Enumerable.Range(0, 2 * ITEMS).Select(index => Built(index, replicaOf: index / 2)).ToList();
            var warnings = new List<string>();

            var outcome = await GridReassignment.DistributeAsync(
                nodes,
                tasks,
                (group, _) => Task.FromResult(group.Node.NodeId == healthy.NodeId ? Completed(group) : Failed(group)),
                warnings.Add,
                CancellationToken.None);

            var dropped = warnings.Where(warning => warning.Contains("dropped")).ToList();

            Assert.That(outcome.Failed, Is.False);
            Assert.That(dropped, Has.Count.EqualTo(1));
            Assert.That(dropped[0], Does.Contain($"{ITEMS} copies of {ITEMS} item(s) were dropped"));
            Assert.That(warnings, Has.Count.LessThanOrEqualTo(4));
        }

        #endregion

        #region Cancel Tests

        [Test]
        public void NoRoundBeginsAfterACancelTest()
        {
            // A cancel makes the deliveries of a job fail. When they have all failed before the wait for
            // them sees the cancel, the work of every node was sent out once more.
            using var cancellation = new CancellationTokenSource();
            int batches = 0;

            var running = GridReassignment.DistributeAsync(
                new[] { Node(20), Node(10) },
                new[] { Built(0), Built(1), Built(2) },
                (group, _) =>
                {
                    batches++;

                    if (batches == 2)
                        cancellation.Cancel();

                    return Task.FromResult(Failed(group));
                },
                null,
                cancellation.Token);

            Assert.That(async () => await running, Throws.InstanceOf<OperationCanceledException>());
            Assert.That(batches, Is.EqualTo(2));
        }

        #endregion
    }
}
