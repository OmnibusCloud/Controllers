using OutWit.Controller.Matrices.Activities;
using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Matrices.Model.Interfaces;
using OutWit.Controller.Testing;

namespace OutWit.Controller.Matrices.Tests.Wire;

/// <summary>
/// The names and the wire layout of the matrices, the vectors and their activities.
/// </summary>
[TestFixture]
public sealed class MatricesWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Matrices", "OutWit.Controller.Matrices.Tests", "Wire", "wire-layout.baseline.json");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivityMatrix).Assembly, typeof(WitMatrix<>).Assembly],
        new Dictionary<Type, object>
        {
            [typeof(double)] = 2.25,
            [typeof(WitMatrix<double>)] = WitMatrix<double>.Create(2, 3, [1.5, 2.5, 3.5, 4.5, 5.5, 6.5]),
            [typeof(WitMatrixSparse<double>)] = new WitMatrixSparse<double>(2, 3, [1.5, 2.5], [0, 2], [0, 1, 2]),
            [typeof(WitVector<double>)] = WitVector<double>.Create([1.5, 2.5], VectorType.Column),
            [typeof(WitVectorSparse<double>)] = new WitVectorSparse<double>(4, [1.5, 2.5], [1, 3], VectorType.Column)
        });

    #endregion

    #region Layout Tests

    [Test]
    public void TheNamesScriptsUseAreTheBaselinesTest()
    {
        WireLayoutChecks.NamesAreTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void EveryTypeThatTravelsHasTheBaselinesLayoutTest()
    {
        WireLayoutChecks.LayoutIsTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void TheBytesOfTheBaselineAreReadTest()
    {
        WireLayoutChecks.TheBaselinesBytesAreRead(m_layout, BASELINE);
    }

    #endregion
}
