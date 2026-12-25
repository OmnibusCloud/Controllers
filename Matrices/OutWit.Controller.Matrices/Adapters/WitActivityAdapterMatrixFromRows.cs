using Microsoft.Extensions.Logging;
using OutWit.Common.Interfaces;
using OutWit.Controller.Matrices.Activities;
using OutWit.Controller.Matrices.Interfaces;
using OutWit.Controller.Matrices.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Matrices.Adapters
{
    internal sealed class WitActivityAdapterMatrixFromRows : WitActivityAdapterFunction<WitActivityMatrixFromRows>, IWitActivityAdapter<WitActivityMatrixFromRows>
    {
        #region Constructors

        public WitActivityAdapterMatrixFromRows(IWitProcessingManager processingManager, IResources resources, ILogger logger)
            : base(processingManager, logger)
        {
            Resources = resources;
        }

        #endregion

        #region Processing

        protected override Task Process(WitActivityMatrixFromRows activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
        {
            if (!pool.TryGetValue(activity.Rows, out int rowCount))
                throw this.FailedToGetParameterValueException(matrix => matrix.Rows);

            if (!pool.TryGetValue(activity.Columns, out int columnCount))
                throw this.FailedToGetParameterValueException(matrix => matrix.Columns);

            if (!pool.TryGetCollection(activity.Data, out IReadOnlyList<object?[]?>? rows) || rows == null)
                throw this.FailedToGetParameterValueException(matrix => matrix.Data);

            bool result = pool.TrySetValue(activity.ReturnReference, SparseMatrixBuilder.BuildFromRows(rowCount, columnCount, rows, complete: true));

            if (!string.IsNullOrEmpty(activity.ReturnReference) && !result)
                throw this.FailedToSetReturnValueException(activity.ReturnReference);

            return Task.CompletedTask;
        }

        #endregion

        #region Parsing

        protected override WitActivityMatrixFromRows CreateActivity(IWitParameter[] parameters)
        {
            try
            {
                if (parameters.Length != 3)
                    throw this.ParametersCountException(3);

                if (!parameters[0].IsNumericOrReference())
                    throw this.ExpectedNumericException(matrix => matrix.Rows);

                if (!parameters[1].IsNumericOrReference())
                    throw this.ExpectedNumericException(matrix => matrix.Columns);

                if (parameters[2] is not IWitReference data)
                    throw this.ExpectedReferenceException(matrix => matrix.Data);

                return new WitActivityMatrixFromRows
                {
                    Rows = parameters[0],
                    Columns = parameters[1],
                    Data = data
                };
            }
            catch (Exception e)
            {
                Logger.LogError(e, this.ActivityCreateFail(parameters));
                throw this.ActivityCreateFailException(parameters);
            }
        }

        #endregion

        #region Properties

        public IResources Resources { get; }

        #endregion
    }
}
