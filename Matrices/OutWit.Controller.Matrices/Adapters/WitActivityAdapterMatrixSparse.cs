using Microsoft.Extensions.Logging;
using OutWit.Common.Interfaces;
using OutWit.Controller.Matrices.Activities;
using OutWit.Controller.Matrices.Interfaces;
using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Matrices.Model.Interfaces;
using OutWit.Controller.Matrices.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Matrices.Adapters
{
    internal sealed class WitActivityAdapterMatrixSparse : WitActivityAdapterFunction<WitActivityMatrixSparse>, IWitActivityAdapter<WitActivityMatrixSparse>
    {
        #region Constructors

        public WitActivityAdapterMatrixSparse(IWitProcessingManager processingManager, IResources resources, ILogger logger) :
            base(processingManager, logger)
        {
            Resources = resources;
        }

        #endregion

        #region Processing

        protected override async Task Process(WitActivityMatrixSparse activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
        {
            WitMatrixSparse<double>? matrix = null;

            if (activity.Rows == null && activity.Columns == null)
                matrix = BuildFromData(pool, activity.Data);

            else if (!pool.TryGetValue(activity.Rows, out int rowCount))
                throw this.FailedToGetParameterValueException(activityMatrix => activityMatrix.Rows);

            else if (!pool.TryGetValue(activity.Columns, out int columnCount))
                throw this.FailedToGetParameterValueException(activityMatrix => activityMatrix.Columns);

            else if (!pool.TryGetCollection(activity.Data, out IReadOnlyList<object?[]?>? tuple) || tuple == null)
                throw this.FailedToGetParameterValueException(activityMatrix => activityMatrix.Data);
            else
                matrix = SparseMatrixBuilder.Build(rowCount, columnCount, tuple);

            var result = pool.TrySetValue(activity.ReturnReference, matrix);

            if (!string.IsNullOrEmpty(activity.ReturnReference) && !result)
                throw this.FailedToSetReturnValueException(activity.ReturnReference);
        }

        private WitMatrixSparse<double>? BuildFromData(IWitVariablesCollection pool, IWitParameter? data)
        {
            switch (data)
            {
                case IWitReference reference:
                    if (!pool.TryGetValue(reference, out WitMatrixSparse<double>? matrix))
                        throw this.FailedToGetParameterValueException(activityMatrix => activityMatrix.Data);
                    return matrix;

                default:
                    throw this.FailedToGetParameterValueException(activityMatrix => activityMatrix.Data);
            }
        }

        #endregion

        #region Parsing

        protected override WitActivityMatrixSparse CreateActivity(IWitParameter[] parameters)
        {
            try
            {
                switch (parameters.Length)
                {
                    case 1:
                        return CreateActivity(parameters[0]);

                    case 3:
                        return CreateActivity(parameters[0], parameters[1], parameters[2]);

                    default:
                        throw this.ParametersCountException(1, 3);
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e, this.ActivityCreateFail(parameters));
                throw this.ActivityCreateFailException(parameters);
            }
            
        }

        private WitActivityMatrixSparse CreateActivity(IWitParameter data)
        {
            if (data is not IWitReference reference)
                throw this.ExpectedReferenceException(matrix => matrix.Data);

            return new WitActivityMatrixSparse
            {
                Data = reference
            };
        }

        private WitActivityMatrixSparse CreateActivity(IWitParameter rows, IWitParameter columns, IWitParameter data)
        {
            if (!rows.IsNumericOrReference())
                throw this.ExpectedNumericException(matrix => matrix.Rows);

            if (!columns.IsNumericOrReference())
                throw this.ExpectedNumericException(matrix => matrix.Columns);

            if (data is not IWitReference reference)
                throw this.ExpectedReferenceException(matrix => matrix.Data);

            return new WitActivityMatrixSparse
            {
                Rows = rows,
                Columns = columns,
                Data = reference,
            };
        }


        #endregion


        public IResources Resources { get; }

    }
}
