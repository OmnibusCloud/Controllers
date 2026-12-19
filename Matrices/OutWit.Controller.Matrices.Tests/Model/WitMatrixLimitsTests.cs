using MemoryPack;
using OutWit.Common.MemoryPack;
using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Matrices.Model.Math;

namespace OutWit.Controller.Matrices.Tests.Model;

/// <summary>
/// The matrices of the Model at their limits: sizes beyond 32 bits, elements outside of the matrix,
/// and what is read from the wire without a place in it.
/// </summary>
[TestFixture]
public sealed class WitMatrixLimitsTests
{
    #region Dense Tests

    [TestCase(65536, 65536)]
    [TestCase(50000, 50000)]
    [TestCase(int.MaxValue, int.MaxValue)]
    public void ADenseMatrixTooLargeForAnArrayIsRefusedTest(int rows, int columns)
    {
        Assert.That(() => WitMatrix<double>.Create(rows, columns), Throws.ArgumentException.With.Message.Contains("more elements than one array holds"));
        Assert.That(() => WitMatrix<double>.Create(rows, columns, Array.Empty<double>()), Throws.ArgumentException);
    }

    [Test]
    public void AMatrixWithoutElementsIsAMatrixAsBeforeTest()
    {
        Assert.That(WitMatrix<double>.Create(0, 5).Data, Is.Empty);
        Assert.That(WitMatrix<double>.Create(5, 0).RowCount, Is.EqualTo(5));
    }

    #endregion

    #region Sparse Tests

    [TestCase(-1, 0)]
    [TestCase(2, 0)]
    [TestCase(0, -1)]
    [TestCase(0, 3)]
    public void AnElementOutsideOfTheMatrixIsRefusedTest(int row, int column)
    {
        Assert.That(() => WitMatrixSparse<double>.Create(2, 3, [(0, 0, 1.0), (row, column, 2.0)]), Throws.ArgumentException.With.Message.Contains($"row {row} and column {column}"));
    }

    [Test]
    public void TwoElementsInOnePlaceAreRefusedTest()
    {
        Assert.That(() => WitMatrixSparse<double>.Create(2, 2, [(0, 1, 1.0), (1, 1, 5.0), (0, 1, 2.0)]), Throws.ArgumentException.With.Message.Contains("two elements in row 0 and column 1"));
    }

    #endregion

    #region Wire Tests

    [TestCase(new[] { 0, 9, 2 }, new[] { 0, 1 }, "row pointer 9")]
    [TestCase(new[] { 0, 2, 1 }, new[] { 0, 1 }, "row pointer 1")]
    [TestCase(new[] { -1, 1, 2 }, new[] { 0, 1 }, "row pointer -1")]
    [TestCase(new[] { 0, 2 }, new[] { 0, 1 }, "needs 3 row pointers, got 2")]
    [TestCase(new[] { 0, 1, 2 }, new[] { 0 }, "as many column indices, got 1")]
    [TestCase(new[] { 0, 1, 2 }, new[] { 0, 3 }, "column index 3")]
    [TestCase(new[] { 0, 1, 2 }, new[] { -1, 1 }, "column index -1")]
    public void ASparseMatrixThatPointsOutsideIsNotReadTest(int[] rowPointers, int[] columnIndices, string reason)
    {
        byte[] bytes = new WitMatrixSparse<double>(2, 3, [1.5, 2.5], columnIndices, rowPointers).ToMemoryPackBytes();

        Assert.That(() => MemoryPackSerializer.Deserialize<WitMatrixSparse<double>>(bytes), Throws.ArgumentException.With.Message.Contains(reason));
    }

    [Test]
    public void AMatrixWrittenBeforeTheCheckIsStillReadTest()
    {
        // Columns in any order were always good for a product; and the builder of before could leave a
        // value behind the last row that nothing points to.
        byte[] bytes = new WitMatrixSparse<double>(2, 3, [1.5, 2.5, 9.5], [2, 0, 1], [0, 2, 2]).ToMemoryPackBytes();

        var read = bytes.FromMemoryPackBytes<WitMatrixSparse<double>>();

        Assert.That(read!.GetRow(0).GetNonZeroElements(), Is.EqualTo(new[] { (2, 1.5), (0, 2.5) }));
    }

    #endregion

    #region Estimate Tests

    [Test]
    public void TheEstimateCountsTheElementsOfTheRowsItNeedsTest()
    {
        var matrix = WitMatrixSparse<double>.Create(4, 4, [(0, 0, 1.0), (1, 0, 1.0), (1, 1, 1.0), (3, 0, 1.0), (3, 1, 1.0), (3, 2, 1.0)]);

        Assert.That(SparseGustavson.EstimateSparseGustavsonWork(WitVector<double>.Create([0.0, 1.0, 1.0, 1.0]), matrix), Is.EqualTo(5));
        Assert.That(SparseGustavson.EstimateSparseGustavsonWork(WitVector<double>.Create([0.0, 0.0, 0.0, 0.0]), matrix), Is.Zero);
    }

    [Test]
    public void AnEstimateDoesNotWalkTheWholeMatrixTest()
    {
        const int SIZE = 20000;
        var matrix = WitMatrixSparse<double>.Create(SIZE, SIZE, Enumerable.Range(0, SIZE).Select(index => (index, index, 1.5)));
        var row = matrix.GetRow(0);

        long before = GC.GetAllocatedBytesForCurrentThread();
        SparseGustavson.EstimateSparseGustavsonWork(row, matrix);

        // An array of one number for every row of the matrix was made for each row of a product.
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(SIZE));
    }

    #endregion
}
