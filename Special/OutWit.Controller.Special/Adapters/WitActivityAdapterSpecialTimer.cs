using Microsoft.Extensions.Logging;
using OutWit.Common;
using OutWit.Common.Exceptions;
using OutWit.Common.Interfaces;
using OutWit.Controller.Special.Activities;
using OutWit.Controller.Special.Interfaces;
using OutWit.Controller.Special.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Exceptions;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;

namespace OutWit.Controller.Special.Adapters
{
    internal sealed class WitActivityAdapterSpecialTimer : WitActivityAdapterComposite<WitActivitySpecialTimer>, IWitActivityAdapter<WitActivitySpecialTimer>
    {
        #region Constants

        private const string ERROR_INTERVAL = "Timer: the interval must be at least 1 ms, got {0}.";

        #endregion

        #region Constructors

        public WitActivityAdapterSpecialTimer(IWitControllerManager controllerManager, IWitProcessingManager processingManager, IResources resources, ILogger logger)
            :base(controllerManager, processingManager, logger)
        {
            Resources = resources;
        }

        #endregion

        #region Processing

        protected override async Task ProcessInner(WitActivitySpecialTimer activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status, bool reportProgress)
        {
            if (!pool.TryGetValue(activity.Interval, out int intervalMs))
                throw this.FailedToGetParameterValueException(timer => timer.Interval);

            // The limit is counted in intervals: one of no length would never reach it.
            if (intervalMs < 1)
                throw new WitEngineActivityProcessingException<WitActivitySpecialTimer>(string.Format(ERROR_INTERVAL, intervalMs));

            TimeSpan interval = TimeSpan.FromMilliseconds(intervalMs);

            TimeSpan timeout = TimeSpan.MaxValue;
            if (activity.Timeout != null)
            {
                if (!pool.TryGetValue(activity.Timeout, out int timeoutMs))
                    throw this.FailedToGetParameterValueException(timer => timer.Timeout);

                timeout = TimeSpan.FromMilliseconds(timeoutMs);
            }

            CancellationToken cancellationToken = ProcessingManager.CancellationToken(status.JobId);

            // An iteration that breaks or fails ends the wait for the next one.
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            var running = new List<Task>();

            try
            {
                TimeSpan totalTime = TimeSpan.Zero;
                while (totalTime < timeout && !stop.IsCancellationRequested)
                {
                    await ProcessingManager.WaitAsync(status.JobId);
                    ProcessingManager.ThrowIfCancellationRequested(status.JobId);

                    running.RemoveAll(iteration => iteration.IsCompletedSuccessfully);
                    running.Add(RunIteration(activity.Activities, pool, activityStatus, status, stop));

                    await Wait(interval, stop.Token, cancellationToken);

                    totalTime = totalTime.Add(interval);
                }
            }
            finally
            {
                // The iterations are the timer's work: it is over when they are, and what failed in the
                // last of them has failed the timer.
                await Task.WhenAll(running);
            }
        }

        private static async Task Wait(TimeSpan interval, CancellationToken stop, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(interval, stop);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The timer stops itself: nobody cancelled the job.
            }
        }

        /// <summary>Runs the block once, beside the timer. Iterations longer than the interval overlap.</summary>
        private Task RunIteration(IEnumerable<IWitActivity> activities, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status, CancellationTokenSource stop)
        {
            return Task.Run(async () =>
            {
                // Break and Continue speak of the timer's iterations, not of the loop around it.
                IWitActivityStatus iteration = activityStatus?.Child() ?? new WitActivityStatus();

                foreach (var childActivity in activities)
                {
                    if (status.IsFailed() || iteration.LeavesBlock())
                        break;

                    await ProcessingManager.WaitAsync(status.JobId);
                    ProcessingManager.ThrowIfCancellationRequested(status.JobId);

                    status.AddOfLoop(await ControllerManager.Process(status.EngineId, status.JobId, childActivity, iteration, pool, false));
                }

                if (iteration.ShouldBreak || status.IsFailed())
                    stop.Cancel();
            });
        }

        #endregion

        #region Parsing

        protected override WitActivitySpecialTimer CreateActivity(IWitParameter[] parameters)
        {
            try
            {
                switch (parameters.Length)
                {
                    case 1:
                        return CreateActivity(parameters[0]);

                    case 2:
                        return CreateActivity(parameters[0], parameters[1]);

                    default:
                        throw this.ParametersCountException(1, 2);
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e, this.ActivityCreateFail(parameters));
                throw this.ActivityCreateFailException(parameters);
            }
     
        }

        private WitActivitySpecialTimer CreateActivity(IWitParameter interval)
        {
            if (!interval.IsNumericOrReference())
                throw this.ExpectedNumericException(timer => timer.Interval);

            return new WitActivitySpecialTimer
            {
                Interval = interval
            };
        }

        private WitActivitySpecialTimer CreateActivity(IWitParameter interval, IWitParameter timeout)
        {
            if (!interval.IsNumericOrReference())
                throw this.ExpectedNumericException(timer => timer.Interval);

            if (!timeout.IsNumericOrReference())
                throw this.ExpectedNumericException(timer => timer.Timeout);

            return new WitActivitySpecialTimer
            {
                Interval = interval,
                Timeout = timeout
            };
        }

        #endregion

        public IResources Resources { get; }
    }
}
