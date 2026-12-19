using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Matrices.Activities
{
    /// <summary>
    /// Puts the rows of a distributed product back into a matrix: <c>Matrix.FromRows(rows, columns, data)</c>.
    /// Unlike <see cref="WitActivityMatrixSparse"/>, which takes a row that is not given for a row of
    /// zeros, it fails when one is missing: a node may have lost its answer.
    /// </summary>
    [Activity("Matrix.FromRows")]
    [MemoryPackable]
    public sealed partial class WitActivityMatrixFromRows : WitActivityFunction
    {
        #region Functions

        protected override string InnerString()
        {
            return $"{Rows}, {Columns}, {Data}";
        }

        #endregion

        #region Model Base

        public override bool Is(ModelBase modelBase, double tolerance = 1E-07)
        {
            if (modelBase is not WitActivityMatrixFromRows activity)
                return false;

            return base.Is(activity, tolerance)
                   && Rows.Check(activity.Rows)
                   && Columns.Check(activity.Columns)
                   && Data.Check(activity.Data);
        }

        protected override WitActivityMatrixFromRows InnerClone()
        {
            return new WitActivityMatrixFromRows
            {
                Rows = Rows?.Clone() as IWitParameter,
                Columns = Columns?.Clone() as IWitParameter,
                Data = Data?.Clone() as IWitReference
            };
        }

        #endregion

        #region Properties

        /// <summary>How many rows the matrix has.</summary>
        [MemoryPackAllowSerialize]
        public IWitParameter? Rows { get; init; }

        /// <summary>How many columns the matrix has.</summary>
        [MemoryPackAllowSerialize]
        public IWitParameter? Columns { get; init; }

        /// <summary>The rows: tuples of a row index and a row, in any order.</summary>
        [MemoryPackAllowSerialize]
        public IWitReference? Data { get; init; }

        #endregion
    }
}
