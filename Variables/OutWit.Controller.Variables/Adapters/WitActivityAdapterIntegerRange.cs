using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OutWit.Common.Interfaces;
using OutWit.Controller.Variables.Activities;
using OutWit.Controller.Variables.Interfaces;
using OutWit.Controller.Variables.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Variables.Adapters
{
    internal sealed class WitActivityAdapterIntegerRange : WitActivityAdapterFunction<WitActivityIntegerRange>, IWitActivityAdapter<WitActivityIntegerRange>
    {
        #region Constructors

        public WitActivityAdapterIntegerRange(IWitProcessingManager processingManager, IResources resources, ILogger logger) :
            base(processingManager, logger)
        {
            Resources = resources;
        } 

        #endregion

        #region Processing

        protected override async Task Process(WitActivityIntegerRange activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
        {
            if (!pool.TryGetValue(activity.From, out int from))
                throw this.FailedToGetParameterValueException(range => range.From);
            
            if (!pool.TryGetValue(activity.To, out int to))
                throw this.FailedToGetParameterValueException(range => range.To);
            
            int step = 1;
            if (activity.Step != null && !pool.TryGetValue(activity.Step, out step))
                throw this.FailedToGetParameterValueException(range => range.Step);

            IReadOnlyList<int> values = Ranges.Whole(from, to, step);

            bool result = pool.TrySetValue(activity.ReturnReference, values);

            if (!string.IsNullOrEmpty(activity.ReturnReference) && !result)
                throw this.FailedToSetReturnValueException(activity.ReturnReference);
        } 

        #endregion

        #region Parsing

        protected override WitActivityIntegerRange CreateActivity(IWitParameter[] parameters)
        {
            try
            {
                switch (parameters.Length)
                {
                    case 2:
                        return CreateActivity(parameters[0], parameters[1]);
                    case 3:
                        return CreateActivity(parameters[0], parameters[1], parameters[2]);

                    default:
                        throw this.ParametersCountException(2, 3);
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e, this.ActivityCreateFail(parameters));
                throw this.ActivityCreateFailException(parameters);

            }
        }
        
        private WitActivityIntegerRange CreateActivity(IWitParameter from, IWitParameter to)
        {
            if (!from.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.From);
            
            if (!to.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.To);

            return new WitActivityIntegerRange
            {
                From = from,
                To = to,
            };
        }
        
        private WitActivityIntegerRange CreateActivity(IWitParameter from, IWitParameter to, IWitParameter step)
        {
            if (!from.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.From);
            
            if (!to.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.To);
            
            if (!step.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.Step);

            return new WitActivityIntegerRange
            {
                From = from,
                To = to,
                Step = step
            };
        }

        #endregion

        public IResources Resources { get; }

    }
}
