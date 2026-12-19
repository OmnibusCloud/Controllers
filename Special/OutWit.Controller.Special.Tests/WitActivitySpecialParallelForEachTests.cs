using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OutWit.Common.MemoryPack;
using OutWit.Common.NUnit;
using OutWit.Common.Utils;
using OutWit.Controller.Special.Activities;
using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;
using OutWit.Engine.Data.Arrays;
using OutWit.Engine.Data.Conditions;
using OutWit.Engine.Data.Constants;
using OutWit.Engine.Data.Exceptions;
using OutWit.Engine.Data.References;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Tests
{
    [TestFixture]
    public class WitActivitySpecialParallelForEachTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            WitEngineSdk.Instance.Reload(false, new TestLog());
        }

        [Test]
        public void ConstructorsTest()
        {
            var activity = new WitActivitySpecialParallelForEach
            {
                IterationVariable = (WitReference)"obj",
                Keyword = (WitCondition)"in",
                Collection = (WitArray)new IWitParameter[]
                {
                    (WitConstantNumeric)"10",
                    (WitConstantNumeric)"20",
                    (WitConstantNumeric)"30"
                }
            };
            Assert.That(activity.StagesCount, Is.EqualTo(0));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.IterationVariable, Was.EqualTo((WitReference)"obj"));
            Assert.That(activity.Keyword, Was.EqualTo((WitCondition)"in"));
            Assert.That(activity.Collection, Was.EqualTo((WitArray)new IWitParameter[]
            {
                (WitConstantNumeric)"10",
                (WitConstantNumeric)"20",
                (WitConstantNumeric)"30"
            }));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Parallel.ForEach(obj in [10, 20, 30])
                                                        {
                                                        }
                                                        """));

            activity = new WitActivitySpecialParallelForEach
            {
                IterationVariable = (WitReference)"obj",
                Keyword = (WitCondition)"in",
                Collection = (WitReference)"collection"
            };
            Assert.That(activity.StagesCount, Is.EqualTo(0));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.IterationVariable, Was.EqualTo((WitReference)"obj"));
            Assert.That(activity.Keyword, Was.EqualTo((WitCondition)"in"));
            Assert.That(activity.Collection, Was.EqualTo((WitReference)"collection"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Parallel.ForEach(obj in collection)
                                                        {
                                                        }
                                                        """));

            activity.AddVariable(new WitVariableObject("obj"));
            activity.AddActivity(new WitActivitySpecialTrace
            {
                Message = (WitConstantString)"test1"
            });
            activity.AddActivity(new WitActivitySpecialTrace
            {
                Message = (WitConstantString)"test2"
            });

            Assert.That(activity.StagesCount, Is.EqualTo(2));
            Assert.That(activity.Activities.Count, Is.EqualTo(2));
            Assert.That(activity.Variables.Count, Is.EqualTo(1));
            Assert.That(activity.IterationVariable, Was.EqualTo((WitReference)"obj"));
            Assert.That(activity.Keyword, Was.EqualTo((WitCondition)"in"));
            Assert.That(activity.Collection, Was.EqualTo((WitReference)"collection"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Parallel.ForEach(obj in collection)
                                                        {
                                                            Object:obj;
                                                        
                                                            Trace("test1");
                                                            Trace("test2");
                                                        }
                                                        """));
        }

        [Test]
        public void IsTest()
        {
            var activity = new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitReference)"collection"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            Assert.That(activity, Was.EqualTo(activity.Clone()));
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.StagesCount, 20)));
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.IterationVariable, (WitReference)"obj1")));
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.Keyword, (WitCondition)"or")));
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.Collection, (WitConstantNumeric)"collection1")));
            Assert.That(activity, Was.Not.EqualTo(new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitReference)"collection"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test3"
                })));
        }

        [Test]
        public void CloneTest()
        {
            var activity = new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitReference)"collection"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.Clone() as WitActivitySpecialParallelForEach;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.IterationVariable, Was.EqualTo((WitReference)"obj"));
            Assert.That(clone.Keyword, Was.EqualTo((WitCondition)"in"));
            Assert.That(clone.Collection, Was.EqualTo((WitReference)"collection"));
        }
        
        [Test]
        public void MemoryPackCloneTest()
        {
            var activity = new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitReference)"collection"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.MemoryPackClone() as WitActivitySpecialParallelForEach;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.IterationVariable, Was.EqualTo((WitReference)"obj"));
            Assert.That(clone.Keyword, Was.EqualTo((WitCondition)"in"));
            Assert.That(clone.Collection, Was.EqualTo((WitReference)"collection"));
        }

        [Test]
        public void ParseActivityTest()
        {
            var script = """
                         Job:TestJob()
                         {
                             Parallel.ForEach(obj in [10, 20, 30])
                             {
                                Object:obj;
                                                                                 
                                Trace("test1");
                                Trace("test2");
                             }
                         }
                         """;

            var job = WitEngineSdk.Instance.Compile(script);
            Assert.That(job.MemoryPackClone(), Was.EqualTo(job));
            Assert.That(job.Activities.Count, Is.EqualTo(1));
            Assert.That(job.Variables.Count, Is.EqualTo(0));
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitArray)new IWitParameter[]
                    {
                        (WitConstantNumeric)"10",
                        (WitConstantNumeric)"20",
                        (WitConstantNumeric)"30"
                    }
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                })));

            script = """
                     Job:TestJob()
                     {
                         Parallel.ForEach(obj in collection)
                         {
                            Trace("test1");
                            Trace("test2");
                         }
                     }
                     """;

            job = WitEngineSdk.Instance.Compile(script);
            Assert.That(job.MemoryPackClone(), Was.EqualTo(job));
            Assert.That(job.Activities.Count, Is.EqualTo(1));
            Assert.That(job.Variables.Count, Is.EqualTo(0));
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialParallelForEach
                {
                    IterationVariable = (WitReference)"obj",
                    Keyword = (WitCondition)"in",
                    Collection = (WitReference)"collection"
                }
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                })
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                })));
        }

        [Test]
        public void ParseActivityWrongParametersTest()
        {
            var script = """
                         Job:TestJob()
                         {
                            Parallel.ForEach(obj)
                            {
                                Object:obj;
                                              
                                Trace("test1");
                                Trace("test2");
                            }
                         }
                         """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialParallelForEach>>());

            script = """
                     Job:TestJob()
                     {
                        Parallel.ForEach(obj > collection)
                        {
                            Object:obj;
                                          
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialParallelForEach>>());
        }
        
        [Test]
        public void ParallelForEachTest()
        {
            Assume.That(Environment.ProcessorCount, Is.GreaterThanOrEqualTo(3), "three items run at once on three processors");

            var run = JobRun.OfBody("""
                String:result;
                Trace("before invoke");
                Parallel.ForEach(str in ["invoke1", "invoke2", "invoke3"])
                {
                    Trace(str);
                    Pause(1000);
                    Trace("done");
                    result = str;
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Started, Is.True);
            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
            Assert.That(run.Messages, Has.Count.EqualTo(8));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).Take(3), Is.EquivalentTo(new[] { "invoke1", "invoke2", "invoke3" }), "the items run at the same time: all have begun before one has ended");
            Assert.That(run.Messages.Skip(4).Take(3), Is.All.EqualTo("done"));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
            Assert.That(run["result"], Is.AnyOf("invoke1", "invoke2", "invoke3"));
        }

        [Test]
        public void ParallelForEachWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.ForEach(str in ["invoke1", "invoke2", "invoke3"])
                {
                    Trace(str, true);
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Progress, Has.Count.EqualTo(2));
            Assert.That(run.Messages.Take(1), Is.EqualTo(new[] { "before invoke" }));
            Assert.That(run.Messages.Skip(1), Is.Not.Empty.And.SubsetOf(new[] { "invoke1", "invoke2", "invoke3" }), "what had not begun when one failed may be left out");
        }

        [Test]
        public void ParallelForEachNestedTest()
        {
            var run = JobRun.OfBody("""
                String:result1;
                String:result2;
                Trace("before invoke");
                Parallel.ForEach(str1 in ["invoke11", "invoke12"])
                {
                    Trace(str1);
                    Parallel.ForEach(str2 in ["invoke21", "invoke22", "invoke23"])
                    {
                        Trace(str2);
                        result1 = str1;
                        result2 = str2;
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).SkipLast(1), Is.EquivalentTo(new[] { "invoke11", "invoke21", "invoke22", "invoke23", "invoke12", "invoke21", "invoke22", "invoke23" }));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
            Assert.That(run["result1"], Is.AnyOf("invoke11", "invoke12"));
            Assert.That(run["result2"], Is.AnyOf("invoke21", "invoke22", "invoke23"));
        }

        [Test]
        public void ParallelForEachNestedWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                ForEach(str1 in ["invoke11", "invoke12"])
                {
                    Trace(str1);
                    Parallel.ForEach(str2 in ["invoke21", "invoke22", "invoke23"])
                    {
                        Trace(str2, true);
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Progress, Has.Count.EqualTo(2));
            Assert.That(run.Messages.Take(2), Is.EqualTo(new[] { "before invoke", "invoke11" }));
            Assert.That(run.Messages.Skip(2), Is.Not.Empty.And.SubsetOf(new[] { "invoke21", "invoke22", "invoke23" }), "what had not begun when one failed may be left out");
        }

        [Test]
        public void ParallelForEachWithCancelTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.ForEach(str1 in ["invoke11", "invoke12"])
                {
                    Trace(str1);
                    Parallel.ForEach(str2 in ["invoke21", "invoke22", "invoke23"])
                    {
                        Pause(30000);
                        Trace(str2);
                    }
                }
                Trace("after invoke");
                """).On("invoke11", JobRun.CancelSoon).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(run.Status.Duration, Is.LessThan(JobWaits.LONG_PAUSE / 2), "the cancel was seen only when the pause was over");
            Assert.That(run.Messages, Does.Not.Contain("invoke21"));
            Assert.That(run.Messages, Does.Not.Contain("after invoke"));
            Assert.That(run.Progress, Has.Count.EqualTo(1));
        }

        [Test]
        public void ParallelForEachWithPauseTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.ForEach(str1 in ["invoke11", "invoke12"])
                {
                    Trace(str1);
                    Parallel.ForEach(str2 in ["invoke21", "invoke22", "invoke23"])
                    {
                        Pause(50);
                        Trace(str2);
                    }
                }
                Trace("after invoke");
                """).On("before invoke", task => task.Pause()).Start();

            run.WaitFor("before invoke");
            Assert.That(run.FinishesIn(JobWaits.MOMENT), Is.False, "a paused job goes on");
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke" }));

            run.Resume();
            run.Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).SkipLast(1), Is.EquivalentTo(new[] { "invoke11", "invoke21", "invoke22", "invoke23", "invoke12", "invoke21", "invoke22", "invoke23" }));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
        }

    }
}