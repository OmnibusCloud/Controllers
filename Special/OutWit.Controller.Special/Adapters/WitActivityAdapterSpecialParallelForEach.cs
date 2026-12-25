using Microsoft.Extensions.Logging;
using OutWit.Common.Interfaces;
using OutWit.Common.Serialization;
using OutWit.Controller.Special.Activities;
using OutWit.Controller.Special.Interfaces;
using OutWit.Controller.Special.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Variables;
using System.Collections.Generic;
using System.Threading;

namespace OutWit.Controller.Special.Adapters
{
    internal sealed class WitActivityAdapterSpecialParallelForEach : WitActivityAdapterComposite<WitActivitySpecialParallelForEach>, IWitActivityAdapter<WitActivitySpecialParallelForEach>
    {
        #region Constructors

        public WitActivityAdapterSpecialParallelForEach(IWitControllerManager controllerManager, IWitProcessingManager processingManager, IResources resources, ILogger logger)
            :base(controllerManager, processingManager, logger)
        {
            Resources = resources;
        }

        #endregion

        #region Processing

        protected override async Task ProcessInner(WitActivitySpecialParallelForEach activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status, bool reportProgress)
        {
            if (activity.Activities.Count == 0)
                return;

            if (!pool.TryGetObject(activity.Collection, out object? collectionObject) || collectionObject is not IEnumerable collection)
                throw this.FailedToGetParameterValueException(forEach => forEach.Collection);
            
            var iterationVariableName = activity.IterationVariable?.Reference;
            if(string.IsNullOrEmpty(iterationVariableName))
                throw this.FailedToGetParameterValueException(forEach => forEach.IterationVariable);
            
            bool stopped = false;

            // Break lets no new iteration begin; those that run go to their end.
            IEnumerable<object> items = collection.Cast<object>().TakeWhile(_ => !Volatile.Read(ref stopped));

            await Parallel.ForEachAsync(items, ProcessingManager.CancellationToken(status.JobId), async (value, token) =>
            {
                // Break and Continue speak of this loop's iterations, not of the loop around it.
                IWitActivityStatus iteration = activityStatus?.Child() ?? new WitActivityStatus();

                var variables = BuildVariables(activity, pool, iterationVariableName, value);

                foreach (var childActivity in activity.Activities.Select(child => (IWitActivity)child.Clone()))
                {
                    if (status.IsFailed() || iteration.LeavesBlock())
                        break;

                    await ProcessingManager.WaitAsync(status.JobId);
                    ProcessingManager.ThrowIfCancellationRequested(status.JobId);

                    status.AddOfLoop(await ControllerManager.Process(status.EngineId, status.JobId, childActivity, iteration, variables, false));
                }

                if (iteration.ShouldBreak)
                    Volatile.Write(ref stopped, true);
            });
        }
        
        /// <summary>
        /// The variables of one iteration. Iterations run side by side, so what the block declares is
        /// a copy for each of them (and so are its activities: a nested block declares variables of
        /// its own); what is declared around the block is shared.
        /// </summary>
        private static IWitVariablesCollection BuildVariables(WitActivitySpecialParallelForEach activity, IWitVariablesCollection pool, string iterationVariableName, object value)
        {
            var variables = new WitVariableCollection();

            if (value is string || value is not IEnumerable collection)
                variables.Add(new WitVariableObject(iterationVariableName, value));
            else
            {
                int i = 1;
                foreach(object? item in collection)
                    variables.Add(new WitVariableObject($"{iterationVariableName}.Item{i++}", item));
            }
            
            return variables.Join((IWitVariablesCollection)activity.Variables.Clone()).Join(pool);
        }

        #endregion

        #region Parsing


        protected override WitActivitySpecialParallelForEach CreateActivity(IWitParameter[] parameters)
        {
            try
            {
                switch (parameters.Length)
                {
                    case 3:
                        return CreateActivity(parameters[0], parameters[1], parameters[2]);

                    default:
                        throw this.ParametersCountException(3);
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e, this.ActivityCreateFail(parameters));
                throw this.ActivityCreateFailException(parameters);
            }
        }

        private WitActivitySpecialParallelForEach CreateActivity(IWitParameter iterationVariable, IWitParameter keyword, IWitParameter collection)
        {
            if (iterationVariable is not IWitReference iterationVariableReference)
                throw this.ExpectedReferenceException(specialIf => specialIf.IterationVariable);

            if (keyword is not IWitCondition keywordValue || keywordValue.Condition?.ToLower() != "in")
                throw this.ExpectedConditionException(specialIf => specialIf.Keyword);

            if (!collection.IsArrayOrReference())
                throw this.ExpectedArrayException(specialIf => specialIf.Collection);

            return new WitActivitySpecialParallelForEach
            {
                IterationVariable = iterationVariableReference,
                Keyword = keywordValue,
                Collection = collection
            };
        }

        #endregion


        public IResources Resources { get; }
    }
}
