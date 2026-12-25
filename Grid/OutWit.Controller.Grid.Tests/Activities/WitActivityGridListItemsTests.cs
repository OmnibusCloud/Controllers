using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OutWit.Controller.Grid.Tests.Mock;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Grid.Tests.Activities
{
    /// <summary>
    /// An item that is a list. A transformer names its elements (<c>item.Item1</c>) or the item
    /// itself, and a task carries what the transformer names and nothing else. Up to 1.4.0 the item
    /// itself was not there, and every element of every item went to the node, named or not.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    public class WitActivityGridListItemsTests
    {
        #region Constants

        private static readonly string[] STRATEGIES = { "Balanced", "Queued" };

        #endregion

        #region Fields

        private MockRecordingNodesManager m_nodes = null!;

        #endregion

        #region Initialization

        [SetUp]
        public void Setup()
        {
            string controllers = TestControllers.FindPath() ?? throw new DirectoryNotFoundException("@Controllers directory not found");

            m_nodes = new MockRecordingNodesManager { CompatibleNodes = new[] { GridTestTasks.Node(1) } };

            WitEngineSdk.Instance.Reload(Guid.NewGuid(), m_nodes, false, new TestLog(), controllers);
        }

        #endregion

        #region Tools

        private static JobRun Run(string strategy, string collection, string call)
        {
            return JobRun.OfBody($"""
                                  ProcessingOptions:opts = ProcessingOptions("{strategy}");
                                  Array:first = [1, 2];
                                  Array:second = ["a", "b"];
                                  Int:offset = Int(7);
                                  TupleCollection:pairs = Zip(first, second);
                                  StringCollection:texts = ["a", "b"];
                                  {collection}:out = Grid.ForEach({call};
                                  """).Start().Finish();
        }

        private IReadOnlyList<string> Pools()
        {
            return m_nodes.Sent
                .Select(line => line.Split(" | ")[1])
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
        }

        #endregion

        #region Tests

        [TestCaseSource(nameof(STRATEGIES))]
        public void ATaskCarriesTheElementsItsTransformerNamesTest(string strategy)
        {
            var run = Run(strategy, "StringCollection", "pair in pairs, opts) => String(pair.Item2)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(((IEnumerable)run["out"]!).Cast<string>().OrderBy(text => text), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(Pools(), Is.EqualTo(new[] { "pool: pair.Item2=\"a\", return0=null", "pool: pair.Item2=\"b\", return1=null" }));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void AnItemThatIsAListIsThereUnderItsOwnNameTest(string strategy)
        {
            var run = Run(strategy, "ObjectCollection", "pair in pairs, opts) => Object(pair)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(Pools(), Is.EqualTo(new[] { "pool: pair=[1, \"a\"], return0=null", "pool: pair=[2, \"b\"], return1=null" }));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void ATransformerThatNamesNothingOfAnItemIsSentNothingOfItTest(string strategy)
        {
            var run = Run(strategy, "IntCollection", "pair in pairs, opts) => Int(offset)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(Pools(), Is.EqualTo(new[] { "pool: offset=7, return0=null", "pool: offset=7, return1=null" }));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void AnElementTheItemDoesNotHaveFailsTheCallAsBeforeTest(string strategy)
        {
            var run = Run(strategy, "ObjectCollection", "pair in pairs, opts) => Object(pair.Item3)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void AnItemHidesAVariableOfTheScriptWithItsNameTest(string strategy)
        {
            var run = Run(strategy, "ObjectCollection", "first in pairs, opts) => Object(first)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(Pools(), Is.EqualTo(new[] { "pool: first=[1, \"a\"], return0=null", "pool: first=[2, \"b\"], return1=null" }));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void AnItemThatIsATextIsOneValueAsBeforeTest(string strategy)
        {
            var run = Run(strategy, "StringCollection", "text in texts, opts) => String(text)");

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(Pools(), Is.EqualTo(new[] { "pool: return0=null, text=\"a\"", "pool: return1=null, text=\"b\"" }));
        }

        #endregion
    }
}
