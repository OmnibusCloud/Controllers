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
    public class WitActivitySpecialLoopTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            WitEngineSdk.Instance.Reload(false);
        }

        [Test]
        public void ConstructorsTest()
        {
            var activity = new WitActivitySpecialLoop
            {
                IterationsCount = (WitConstantNumeric)"10",
            };
            Assert.That(activity.StagesCount, Is.EqualTo(0));
            Assert.That(activity.Activities.Count, Is.EqualTo(0));
            Assert.That(activity.Variables.Count, Is.EqualTo(0));
            Assert.That(activity.IterationsCount, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Loop(10)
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
            Assert.That(activity.IterationsCount, Was.EqualTo((WitConstantNumeric)"10"));
            Assert.That(activity.ToString(), Is.EqualTo("""
                                                        Loop(10)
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
            var activity = new WitActivitySpecialLoop
                {
                    IterationsCount = (WitConstantNumeric)"10",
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
            Assert.That(activity, Was.Not.EqualTo(activity.With(x => x.IterationsCount, (WitConstantNumeric)"11")));
            Assert.That(activity, Was.Not.EqualTo(new WitActivitySpecialLoop
                {
                    IterationsCount = (WitConstantNumeric)"10",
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
            var activity = new WitActivitySpecialLoop
                {
                    IterationsCount = (WitConstantNumeric)"10",
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.Clone() as WitActivitySpecialLoop;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.IterationsCount, Was.EqualTo((WitConstantNumeric)"10"));
        }
        
        [Test]
        public void MemoryPackCloneTest()
        {
            var activity = new WitActivitySpecialLoop
                {
                    IterationsCount = (WitConstantNumeric)"10",
                }
                .WithVariable(new WitVariableObject("obj"))
                .WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test1"
                }).WithActivity(new WitActivitySpecialTrace
                {
                    Message = (WitConstantString)"test2"
                });

            var clone = activity.MemoryPackClone() as WitActivitySpecialLoop;

            Assert.That(clone, Was.EqualTo(activity));
            Assert.That(clone.StagesCount, Is.EqualTo(2));
            Assert.That(clone.Activities.Count, Is.EqualTo(2));
            Assert.That(clone.Variables.Count, Is.EqualTo(1));
            Assert.That(clone.IterationsCount, Was.EqualTo((WitConstantNumeric)"10"));
        }

        [Test]
        public void ParseActivityTest()
        {
            var script = """
                     Job:TestJob()
                     {
                        Loop(10)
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
            Assert.That(job.Activities.Single(), Was.EqualTo(new WitActivitySpecialLoop
                {
                    IterationsCount = (WitConstantNumeric)"10",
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
                        Loop()
                        {
                            Object:obj;
                                          
                            Trace("test1");
                            Trace("test2");
                        }
                     }
                     """;

            Assert.That(() => WitEngineSdk.Instance.Compile(script), Throws.InstanceOf<WitEngineActivityParsingException<WitActivitySpecialLoop>>());
        }
        
        [Test]
        public void LoopTest()
        {
            var script = """
                         Job:TestJob()
                         {
                             Trace("before invoke");
                             Loop(3)
                             {
                                Trace("invoke1");
                                Trace("invoke2");
                             }
                             Trace("after invoke");
                         }
                         """;
            var job = WitEngineSdk.Instance.Compile(script);
            var task = WitEngineSdk.Instance.ScheduleProcessing(job);

            var resetEvent = new AutoResetEvent(false);

            bool started = false;
            var messages = new List<string>();
            var progress = new List<double>();

            task.ProcessingStarted += (_) => { started = true;};
            task.ProcessingFinished += (_, __) => { resetEvent.Set(); };
            task.Trace += (_, mes) =>
            {
                messages.Add(mes);
                Console.Write($"{mes}: ");
            };
            task.ProgressChanged += (_, p) =>
            {
                progress.Add(p);
                Console.WriteLine(p);
            };
            task.Run();
            resetEvent.WaitForJob();

            Assert.That(started, Is.True);
            Assert.That(task.Status?.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(messages.Count, Is.EqualTo(8));
            Assert.That(progress.Count, Is.EqualTo(3));
            Assert.That(messages[0], Is.EqualTo("before invoke"));
            Assert.That(messages[1], Is.EqualTo("invoke1"));
            Assert.That(messages[2], Is.EqualTo("invoke2"));
            Assert.That(messages[3], Is.EqualTo("invoke1"));
            Assert.That(messages[4], Is.EqualTo("invoke2"));
            Assert.That(messages[5], Is.EqualTo("invoke1"));
            Assert.That(messages[6], Is.EqualTo("invoke2"));
            Assert.That(messages[7], Is.EqualTo("after invoke"));
        }

        [Test]
        public void LoopWithFailTest()
        {
            var script = """
                     Job:TestJob()
                     {
                         Trace("before invoke");
                         Loop(3)
                         {
                            Trace("invoke1");
                            Trace("invoke2", true);
                         }
                         Trace("after invoke");
                     }
                     """;
            var job = WitEngineSdk.Instance.Compile(script);
            var task = WitEngineSdk.Instance.ScheduleProcessing(job);

            var resetEvent = new AutoResetEvent(false);

            var messages = new List<string>();
            var progress = new List<double>();

            task.ProcessingFinished += (_, __) => { resetEvent.Set(); };
            task.Trace += (_, mes) =>
            {
                messages.Add(mes);
                Console.Write($"{mes}: ");
            };
            task.ProgressChanged += (_, p) =>
            {
                progress.Add(p);
                Console.WriteLine(p);
            };
            task.Run();
            resetEvent.WaitForJob();

            Assert.That(task.Status?.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(progress.Count, Is.EqualTo(2));
            Assert.That(messages.Count, Is.EqualTo(3));
            Assert.That(messages[0], Is.EqualTo("before invoke"));
            Assert.That(messages[1], Is.EqualTo("invoke1"));
            Assert.That(messages[2], Is.EqualTo("invoke2"));
            Assert.That(task.Status.Message, Is.Not.Null);
            Console.WriteLine(task.Status.Message);
        }

        [Test]
        public void LoopNestedTest()
        {
            var script = """
                     Job:TestJob()
                     {
                         Trace("before invoke");
                         Loop(2)
                         {
                            Trace("invoke1");
                            Loop(3)
                            {
                                Trace("invoke2");
                                Trace("invoke3");
                            }
                         }
                         Trace("after invoke");
                     }
                     """;
            var job = WitEngineSdk.Instance.Compile(script);
            var task = WitEngineSdk.Instance.ScheduleProcessing(job);

            var resetEvent = new AutoResetEvent(false);

            var messages = new List<string>();
            var progress = new List<double>();

            task.ProcessingFinished += (_, __) => { resetEvent.Set(); };
            task.Trace += (_, mes) =>
            {
                messages.Add(mes);
                Console.Write($"{mes}: ");
            };
            task.ProgressChanged += (_, p) =>
            {
                progress.Add(p);
                Console.WriteLine(p);
            };
            task.Run();
            resetEvent.WaitForJob();

            Assert.That(task.Status?.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(progress.Count, Is.EqualTo(3));
            Assert.That(messages.Count, Is.EqualTo(16));
            Assert.That(messages[0], Is.EqualTo("before invoke"));
            Assert.That(messages[1], Is.EqualTo("invoke1"));
            Assert.That(messages[2], Is.EqualTo("invoke2"));
            Assert.That(messages[3], Is.EqualTo("invoke3"));
            Assert.That(messages[4], Is.EqualTo("invoke2"));
            Assert.That(messages[5], Is.EqualTo("invoke3"));
            Assert.That(messages[6], Is.EqualTo("invoke2"));
            Assert.That(messages[7], Is.EqualTo("invoke3"));
            Assert.That(messages[8], Is.EqualTo("invoke1"));
            Assert.That(messages[9], Is.EqualTo("invoke2"));
            Assert.That(messages[10], Is.EqualTo("invoke3"));
            Assert.That(messages[11], Is.EqualTo("invoke2"));
            Assert.That(messages[12], Is.EqualTo("invoke3"));
            Assert.That(messages[13], Is.EqualTo("invoke2"));
            Assert.That(messages[14], Is.EqualTo("invoke3"));
            Assert.That(messages[15], Is.EqualTo("after invoke"));
        }

        [Test]
        public void LoopNestedWithFailTest()
        {
            var script = """
                     Job:TestJob()
                     {
                         Trace("before invoke");
                         Loop(2)
                         {
                            Trace("invoke1");
                            Loop(3)
                            {
                                Trace("invoke2", true);
                                Trace("invoke3");
                            }
                         }
                         Trace("after invoke");
                     }
                     """;
            var job = WitEngineSdk.Instance.Compile(script);
            var task = WitEngineSdk.Instance.ScheduleProcessing(job);

            var resetEvent = new AutoResetEvent(false);

            var messages = new List<string>();
            var progress = new List<double>();

            task.ProcessingFinished += (_, __) => { resetEvent.Set(); };
            task.Trace += (_, mes) =>
            {
                messages.Add(mes);
                Console.Write($"{mes}: ");
            };
            task.ProgressChanged += (_, p) =>
            {
                progress.Add(p);
                Console.WriteLine(p);
            };
            task.Run();
            resetEvent.WaitForJob();

            Assert.That(task.Status?.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(progress.Count, Is.EqualTo(2));
            Assert.That(messages.Count, Is.EqualTo(3));
            Assert.That(messages[0], Is.EqualTo("before invoke"));
            Assert.That(messages[1], Is.EqualTo("invoke1"));
            Assert.That(messages[2], Is.EqualTo("invoke2"));
            Assert.That(task.Status.Message, Is.Not.Null);
            Console.WriteLine(task.Status.Message);
        }

        [Test]
        public void LoopWithCancelTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Loop(2)
                {
                    Trace("invoke1");
                    Loop(3)
                    {
                        Trace("invoke2");
                        Pause(30000);
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).On("invoke2", JobRun.CancelSoon).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(run.Status.Duration, Is.LessThan(JobWaits.LONG_PAUSE / 2), "the cancel was seen only when the pause was over");
            Assert.That(run.Progress, Has.Count.EqualTo(1));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2" }));
        }

        [Test]
        public void LoopWithPauseTest()
        {
            var run = JobRun.OfBody("""
                Trace("before invoke");
                Loop(2)
                {
                    Trace("invoke1");
                    Loop(3)
                    {
                        Trace("invoke2");
                        Pause(50);
                        Trace("invoke3");
                    }
                }
                Trace("after invoke");
                """).On("invoke2", task => task.Pause()).Start();

            run.WaitFor("invoke2");
            Assert.That(run.FinishesIn(JobWaits.MOMENT), Is.False, "a paused job goes on");
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2" }));

            run.Resume();
            run.Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
            Assert.That(run.Progress, Has.Count.EqualTo(3));
            Assert.That(run.Messages, Is.EqualTo(new[] { "before invoke", "invoke1", "invoke2", "invoke3", "invoke2", "invoke3", "invoke2", "invoke3", "invoke1", "invoke2", "invoke3", "invoke2", "invoke3", "invoke2", "invoke3", "after invoke" }));
        }
    }
}
