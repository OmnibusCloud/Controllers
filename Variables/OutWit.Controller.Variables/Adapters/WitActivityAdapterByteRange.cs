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
    internal sealed class WitActivityAdapterByteRange : WitActivityAdapterFunction<WitActivityByteRange>, IWitActivityAdapter<WitActivityByteRange>
    {
        #region Constructors

        public WitActivityAdapterByteRange(IWitProcessingManager processingManager, IResources resources, ILogger logger) :
            base(processingManager, logger)
        {
            Resources = resources;
        } 

        #endregion

        #region Processing

        protected override async Task Process(WitActivityByteRange activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
        {
            if (!pool.TryGetValue(activity.From, out byte from))
                throw this.FailedToGetParameterValueException(range => range.From);
            
            if (!pool.TryGetValue(activity.To, out byte to))
                throw this.FailedToGetParameterValueException(range => range.To);
            
            byte step = 1;
            if (activity.Step != null && !pool.TryGetValue(activity.Step, out step))
                throw this.FailedToGetParameterValueException(range => range.Step);

            IReadOnlyList<byte> values = Ranges.Whole(from, to, step);

            bool result = pool.TrySetValue(activity.ReturnReference, values);

            if (!string.IsNullOrEmpty(activity.ReturnReference) && !result)
                throw this.FailedToSetReturnValueException(activity.ReturnReference);
        } 

        #endregion

        #region Parsing

        protected override WitActivityByteRange CreateActivity(IWitParameter[] parameters)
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
        
        private WitActivityByteRange CreateActivity(IWitParameter from, IWitParameter to)
        {
            if (!from.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.From);
            
            if (!to.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.To);

            return new WitActivityByteRange
            {
                From = from,
                To = to,
            };
        }
        
        private WitActivityByteRange CreateActivity(IWitParameter from, IWitParameter to, IWitParameter step)
        {
            if (!from.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.From);
            
            if (!to.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.To);
            
            if (!step.IsNumericOrReference())
                throw this.ExpectedNumericException(range => range.Step);

            return new WitActivityByteRange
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
