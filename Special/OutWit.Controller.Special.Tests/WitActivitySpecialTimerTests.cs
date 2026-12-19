using OutWit.Common.NUnit;
using OutWit.Common.Utils;
using OutWit.Controller.Special.Activities;
using OutWit.Engine.Sdk;
using OutWit.Engine.Data.Constants;
using OutWit.Engine.Data.Exceptions;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Variables;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OutWit.Common.MemoryPack;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Tests
{
    [TestFixture]
    public class WitActivitySpecialTimerTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            WitEngineSdk.Instance.Reload(false, new TestLog());
        }

        [Test]
        public void ConstructorsTest()
        {
            var activity = new WitActivitySpecialTimer
            {
                Interval = (WitConstantNumeric)"10",
            };
            Assert.That(activity.StagesCount, Is.EqualTo(1));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.Interval, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.Timeout, Was.EqualTo(null));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Timer(10)
                                                        {
                                                        }
                                                        """));

            activity = new WitActivitySpecialTimer
            {
                Interval = (WitConstantNumeric)"10",
                Timeout = (WitConstantNumeric)"20"
            };
            Assert.That(activity.StagesCount, Is.EqualTo(1));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.Interval, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.Timeout, Was.EqualTo((WitConstantNumeric)"20"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Timer(10, 20)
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

            Assert.That(activity.StagesCount, Is.EqualTo(1));
            Assert.That(activity.Activities.Count, Is.EqualTo(2));
            Assert.That(activity.Variables.Count, Is.EqualTo(1));
            Assert.That(activity.Interval, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.Timeout, Was.EqualTo((WitConstantNumeric)"20"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Timer(10, 20)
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
            var activity = new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
                    Timeout = (WitConstantNumeric)"20"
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
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.Interval, (WitConstantNumeric)"11")));
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.Timeout, (WitConstantNumeric)"21")));
            Assert.That(activity, Was.Not.EqualTo(new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
                    Timeout = (WitConstantNumeric)"20"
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
            var activity = new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
                    Timeout = (WitConstantNumeric)"20"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.Clone() as WitActivitySpecialTimer;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(1));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(activity.Interval, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.Timeout, Was.EqualTo((WitConstantNumeric)"20"));
        }
        
        [Test]
        public void MemoryPackCloneTest()
        {
            var activity = new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
                    Timeout = (WitConstantNumeric)"20"
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.MemoryPackClone() as WitActivitySpecialTimer;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(1));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(activity.Interval, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.Timeout, Was.EqualTo((WitConstantNumeric)"20"));
        }


        [Test]
        public void ParseActivityTest()
        {
            var script = """
                     Job:TestJob()
                     {
                        Timer(10)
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
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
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
                        Timer(10, 20)
                        {
                            Object:obj;
                     
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            job = WitEngineSdk.Instance.Compile(script);
            Assert.That(job.MemoryPackClone(), Was.EqualTo(job));
            Assert.That(job.Activities.Count, Is.EqualTo(1));
            Assert.That(job.Variables.Count, Is.EqualTo(0));
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialTimer
                {
                    Interval = (WitConstantNumeric)"10",
                    Timeout = (WitConstantNumeric)"20"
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
                        Timer()
                        {
                            Object:obj;
                                          
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialTimer>>());

            script = """
                     Job:TestJob()
                     {
                        Timer("10")
                        {
                            Object:obj;
                                          
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialTimer>>());
        }

        [Test]
        public void TimerTest()
        {
            var run = JobRun.OfBody("""
                Trace("before timer");
                Timer(200, 1200)
                {
                    Trace("tick");
                }
                Trace("after timer");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(1200)));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
            Assert.That(run.Progress.Last(), Is.EqualTo(100));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before timer", "tick", "tick", "tick", "tick", "tick", "tick", "after timer" }));
        }

        [Test]
        public void TimerNestedTest()
        {
            var run = JobRun.OfBody("""
                Trace("before timer");
                Timer(200, 400)
                {
                    Trace("tick");
                    Invoke()
                    {
                        Trace("tac");
                    }
                }
                Trace("after timer");
                """).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Status.Duration, Is.GreaterThan(JobWaits.AtLeast(400)));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
            Assert.That(run.Progress.Last(), Is.EqualTo(100));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before timer", "tick", "tac", "tick", "tac", "after timer" }));
        }
    }
}
