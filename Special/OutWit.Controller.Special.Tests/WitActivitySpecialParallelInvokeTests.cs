using OutWit.Common.NUnit;
using OutWit.Common.Utils;
using OutWit.Controller.Special.Activities;
using OutWit.Engine.Sdk;
using OutWit.Engine.Data.Constants;
using OutWit.Engine.Data.Exceptions;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OutWit.Common.MemoryPack;
using OutWit.Controller.Testing;
using OutWit.Engine.Data.Activities;

namespace OutWit.Controller.Special.Tests
{
    [TestFixture]
    public class WitActivitySpecialParallelInvokeTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            WitEngineSdk.Instance.Reload(false, new TestLog());
        }

        [Test]
        public void ConstructorsTest()
        {
            var activity = new WitActivitySpecialParallelInvoke();
            Assert.That(activity.StagesCount, Is.EqualTo(0));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Parallel.Invoke()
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
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Parallel.Invoke()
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
            var activity = new WitActivitySpecialParallelInvoke()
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
            Assert.That(activity, Was.Not.EqualTo(new WitActivitySpecialParallelInvoke()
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
            var activity = new WitActivitySpecialParallelInvoke()
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.Clone() as WitActivitySpecialParallelInvoke;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
        }
        
        [Test]
        public void MemoryPackCloneTest()
        {
            var activity = new WitActivitySpecialParallelInvoke()
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.MemoryPackClone() as WitActivitySpecialParallelInvoke;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
        }
        
        [Test]
        public void ParseActivityTest()
        {
            var script = """
                         Job:TestJob()
                         {
                             Parallel.Invoke()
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
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialParallelInvoke()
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
                         Parallel.Invoke()
                         {
                            Trace("test1");
                            Trace("test2");
                            
                            Parallel.Invoke()
                            {
                                Trace("test3");
                            }
                         }
                     }
                     """;

            job = WitEngineSdk.Instance.Compile(script);
            Assert.That(job.MemoryPackClone(), Was.EqualTo(job));
            Assert.That(job.Activities.Count, Is.EqualTo(1));
            Assert.That(job.Variables.Count, Is.EqualTo(0));
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialParallelInvoke()
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                })
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                })
                .WithActivity(new WitActivitySpecialParallelInvoke()
                    .WithActivity(new WitActivitySpecialTrace
                    {
                        Message = (WitConstantString)"test3"
                    }))));
        }

        [Test]
        public void ParseActivityWrongParametersTest()
        {

            var script = """
                         Job:TestJob()
                         {
                            Parallel.Invoke(3)
                            {
                                Object:obj;
                                              
                                Trace("test1");
                                Trace("test2");
                            }
                         }
                         """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialParallelInvoke>>());
        }

        [Test]
        public void ParallelInvokeTest()
        {
            Assume.That(Environment.ProcessorCount, Is.GreaterThanOrEqualTo(3), "three activities run at once on three processors");

            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Invoke()
                    {
                        Trace("start1");
                        Pause(1000);
                        Trace("end1");
                    }
                    Invoke()
                    {
                        Trace("start2");
                        Pause(1000);
                        Trace("end2");
                    }
                    Invoke()
                    {
                        Trace("start3");
                        Pause(1000);
                        Trace("end3");
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Started, Is.True);
            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Progress.Max(), Is.EqualTo(100));
            Assert.That(run.Messages, Has.Count.EqualTo(8));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).Take(3), Is.EquivalentTo(new[] { "start1", "start2", "start3" }), "they run at the same time: all have begun before one has ended");
            Assert.That(run.Messages.Skip(4).Take(3), Is.EquivalentTo(new[] { "end1", "end2", "end3" }));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
        }

        [Test]
        public void ParallelInvokeWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Trace("invoke1");
                    Trace("invoke2", true);
                    Trace("invoke3");
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Progress.Max(), Is.LessThan(100));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages, Does.Contain("invoke2"));
            Assert.That(run.Messages, Is.SubsetOf(new[] { "before invoke", "invoke1", "invoke2", "invoke3" }), "what had not begun when one failed may be left out");
        }

        [Test]
        public void ParallelInvokeNestedTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Trace("invoke1");
                    Parallel.Invoke()
                    {
                        Trace("invoke2");
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Progress.Max(), Is.EqualTo(100));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).SkipLast(1), Is.EquivalentTo(new[] { "invoke1", "invoke2", "invoke3" }));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
        }

        [Test]
        public void ParallelInvokeNestedWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Trace("invoke1");
                    Parallel.Invoke()
                    {
                        Trace("invoke2", true);
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Progress.Max(), Is.LessThan(100));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages, Does.Contain("invoke2"));
            Assert.That(run.Messages, Is.SubsetOf(new[] { "before invoke", "invoke1", "invoke2", "invoke3" }), "what had not begun when one failed may be left out");
        }

        [Test]
        public void ParallelInvokeWithCancelTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Trace("invoke1");
                    Parallel.Invoke()
                    {
                        Trace("invoke2");
                        Invoke()
                        {
                            Pause(30000);
                            Trace("invoke3");
                        }
                    }
                }
                Trace("after invoke");
                """).On("invoke2", JobRun.CancelSoon).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(run.Status.Duration, Is.LessThan(JobWaits.LONG_PAUSE / 2), "the cancel was seen only when the pause was over");
            Assert.That(run.Messages, Does.Not.Contain("invoke3"));
            Assert.That(run.Messages, Does.Not.Contain("after invoke"));
        }

        [Test]
        public void ParallelInvokeWithPauseTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Parallel.Invoke()
                {
                    Trace("invoke1");
                    Parallel.Invoke()
                    {
                        Trace("invoke2");
                        Invoke()
                        {
                            Pause(50);
                            Trace("invoke3");
                        }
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
            Assert.That(run.Progress.Max(), Is.EqualTo(100));
            Assert.That(run.Messages.First(), Is.EqualTo("before invoke"));
            Assert.That(run.Messages.Skip(1).SkipLast(1), Is.EquivalentTo(new[] { "invoke1", "invoke2", "invoke3" }));
            Assert.That(run.Messages.Last(), Is.EqualTo("after invoke"));
        }

    }
}