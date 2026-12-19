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
using OutWit.Engine.Data.Constants;
using OutWit.Engine.Data.Exceptions;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Tests
{
    [TestFixture]
    public class WitActivitySpecialDelayedTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            WitEngineSdk.Instance.Reload(false);
        }

        [Test]
        public void ConstructorsTest()
        {
            var activity = new WitActivitySpecialDelayed
            {
                Delay = (WitConstantNumeric)"10",
            };
            Assert.That(activity.StagesCount, Is.EqualTo(0));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.Delay, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Delay(10)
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
            Assert.That(activity.Delay, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Delay(10)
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
            var activity = new WitActivitySpecialDelayed
                {
                    Delay = (WitConstantNumeric)"10",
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
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.Delay, (WitConstantNumeric)"11")));
            Assert.That(activity, Was.Not.EqualTo(new WitActivitySpecialDelayed
                {
                    Delay = (WitConstantNumeric)"10",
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
            var activity = new WitActivitySpecialDelayed
                {
                    Delay = (WitConstantNumeric)"10",
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.Clone() as WitActivitySpecialDelayed;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.Delay, Was.EqualTo((WitConstantNumeric)"10"));
        }
        
        [Test]
        public void MemoryPackCloneTest()
        {
            var activity = new WitActivitySpecialDelayed
                {
                    Delay = (WitConstantNumeric)"10",
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.MemoryPackClone() as WitActivitySpecialDelayed;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.Delay, Was.EqualTo((WitConstantNumeric)"10"));
        }

        [Test]
        public void ParseActivityTest()
        {
            var script = """
                     Job:TestJob()
                     {
                        Delay(10)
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
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialDelayed
                {
                    Delay = (WitConstantNumeric)"10",
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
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
                        Delay()
                        {
                            Object:obj = NULL;
                                          
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialDelayed>>());
        }
        
        [Test]
        public void DelayTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Delay(500)
                {
                    Trace("invoke1");
                    Trace("invoke2");
                    Trace("invoke3");
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Started, Is.True);
            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(500)));
            Assert.That(run.Progress, Has.Count.EqualTo(5));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2", "invoke3", "after invoke" }));
        }

        [Test]
        public void DelayWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Delay(500)
                {
                    Trace("invoke1");
                    Trace("invoke2", true);
                    Trace("invoke3");
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(500)));
            Assert.That(run.Progress, Has.Count.EqualTo(2));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2" }));
        }

        [Test]
        public void DelayNestedTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Delay(500)
                {
                    Trace("invoke1");
                    Delay(200)
                    {
                        Trace("invoke2");
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(700)));
            Assert.That(run.Progress, Has.Count.EqualTo(5));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2", "invoke3", "after invoke" }));
        }

        [Test]
        public void DelayNestedWithFailTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Delay(500)
                {
                    Trace("invoke1");
                    Delay(200)
                    {
                        Trace("invoke2", true);
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Status.Message, Is.Not.Null);
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(700)));
            Assert.That(run.Progress, Has.Count.EqualTo(2));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2" }));
        }

        [Test]
        public void DelayWithCancelTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Invoke()
                {
                    Trace("invoke1");
                    Delay(30000)
                    {
                        Trace("invoke2");
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).On("invoke1", JobRun.CancelSoon).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(run.Status.Duration, Is.LessThan(JobWaits.LONG_PAUSE / 2), "the cancel was seen only when the pause was over");
            Assert.That(run.Progress, Has.Count.EqualTo(2));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1" }));
        }

        [Test]
        public void DelayWithPauseTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Invoke()
                {
                    Trace("invoke1");
                    Delay(50)
                    {
                        Trace("invoke2");
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).On("invoke1", task => task.Pause()).Start();

            run.WaitFor("invoke1");
            Assert.That(run.FinishesIn(JobWaits.MOMENT), Is.False, "a paused job goes on");
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1" }));

            run.Resume();
            run.Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Progress, Has.Count.EqualTo(5));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2", "invoke3", "after invoke" }));
        }
    }
}
