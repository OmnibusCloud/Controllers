using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Matrices.Tests.Activities;

/// <summary>
/// What makes a matrix and what does not: rows of one length, every index inside, no place twice,
/// and for <c>Matrix.FromRows</c> every row there. What was accepted before and lost a number is
/// now an error that names the row or the tuple.
/// </summary>
[TestFixture]
public sealed class WitActivityMatrixBuildingTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Dense Tests

    [TestCase("Matrix:m = [[1, 2, 3], [4], [5, 6, 7, 8, 9]];", "Row 1 has 1 element(s), the first row has 3")]
    [TestCase("VectorCollection:v = [[1, 2, 3], [4], [5, 6, 7, 8, 9]]; Matrix:m = v;", "Row 1 has 1 element(s), the first row has 3")]
    [TestCase("Matrix:m = Matrix(65536, 65536);", "more elements than one array holds")]
    [TestCase("Matrix:m = Matrix(-1, -1);", "cannot have -1 rows")]
    [TestCase("Matrix:m = Matrix(2, 2, [1, 2, 3]);", "must match rows * columns")]
    public void ADenseMatrixThatIsNoneIsRefusedTest(string script, string reason)
    {
        Assert.That(Refusal(JobRun.OfBody(script).Start()), Does.Contain(reason));
    }

    [Test]
    public void ADenseMatrixOfEvenRowsIsBuiltAsBeforeTest()
    {
        var run = JobRun.OfBody("Matrix:m = [[1, 2, 3], [4, 5, 6]];").Start().Finish();

        Assert.That(run["m"], Is.EqualTo((WitMatrix<double>)new double[,] { { 1, 2, 3 }, { 4, 5, 6 } }).Using<WitMatrix<double>>((a, b) => a.Is(b)));
    }

    #endregion

    #region Sparse Tests

    public static IEnumerable<TestCaseData> Misplaced()
    {
        TestCaseData Case(string name, string reason, params object?[][] tuples) => new TestCaseData(tuples, reason).SetArgDisplayNames(name);

        yield return Case("rows numbered from one", "Tuple 1 gives row 2, the matrix has 2", [1, new double[] { 1, 1 }], [2, new double[] { 2, 2 }]);
        yield return Case("a row below zero", "Tuple 0 gives row -1", [[-1, new double[] { 1, 1 }]]);
        yield return Case("a row twice", "Tuple 1 gives row 0 a second time", [0, new double[] { 1, 1 }], [0, new double[] { 9, 9 }]);
        yield return Case("a row too long", "with 3 elements, the matrix has 2 columns", [[0, new double[] { 1, 2, 3 }]]);
        yield return Case("an element below zero", "row -1 and column 0", [[-1, 0, 7.5]]);
        yield return Case("an element under the last row", "row 2 and column 1", [0, 0, 7.5], [2, 1, 2.5]);
        yield return Case("an element beside the last column", "row 0 and column 5", [[0, 5, 7.5]]);
        yield return Case("an element twice", "Tuple 1 gives the element in row 0 and column 0 a second time", [0, 0, 1.5], [0, 0, 2.5]);
        yield return Case("something else", "Tuple 0 is not a row index and a row of Double: [Int32, String]", [[0, "row"]]);
    }

    [TestCaseSource(nameof(Misplaced))]
    public void ATupleWithoutAPlaceIsRefusedByItsNumberTest(object?[][] tuples, string reason)
    {
        Assert.That(Refusal(Sparse("MatrixSparse", tuples)), Does.Contain(reason));
    }

    [Test]
    public void RowsThatAreNotGivenAreZeroAsBeforeTest()
    {
        var run = Sparse("MatrixSparse", [1, new double[] { 0, 5 }], null, [0, new double[] { 1 }]).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(Text(run), Is.EqualTo("1 0 | 0 5"), "a short row is filled with zeros");
    }

    [Test]
    public void ElementsInAnyOrderMakeTheirMatrixAsBeforeTest()
    {
        var run = Sparse("MatrixSparse", [1, 1, 4.5], [0, 1, 2.5], [1, 0, 0.0]).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(Text(run), Is.EqualTo("0 2.5 | 0 4.5"));
    }

    #endregion

    #region Rows Tests

    [Test]
    public void FromRowsMakesTheMatrixOfItsRowsInAnyOrderTest()
    {
        var run = Sparse("Matrix.FromRows", [1, new double[] { 0, 5 }], [0, WitVector<double>.Create([1.0, 0.0])]).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(Text(run), Is.EqualTo("1 0 | 0 5"));
    }

    [Test]
    public void FromRowsWantsEveryRowTest()
    {
        Assert.That(Refusal(Sparse("Matrix.FromRows", [1, new double[] { 0, 5 }], null)), Does.Contain("1 of 2 rows are missing: 0."));
        Assert.That(Refusal(Sparse("Matrix.FromRows")), Does.Contain("2 of 2 rows are missing: 0, 1."));
        Assert.That(Refusal(Sparse("Matrix.FromRows", [0, new double[] { 1 }], [1, new double[] { 1, 2 }])), Does.Contain("with 1 elements, the matrix has 2 columns"));
    }

    #endregion

    #region Columns Tests

    [Test]
    public void TheColumnsOfASparseMatrixAreSparseVectorsTest()
    {
        var run = JobRun.Of("Job:TestJob(MatrixSparse:m) { VectorSparseCollection:all = Matrix.GetColumns(m); VectorSparseCollection:last = Matrix.GetColumns(m, [1]); }").Start(Diagonal()).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(((IReadOnlyList<WitVectorSparse<double>?>)run["all"]!).Select(column => string.Join(" ", column!)), Is.EqualTo(new[] { "1 0", "0 2" }));
        Assert.That(((IReadOnlyList<WitVectorSparse<double>?>)run["last"]!).Select(column => string.Join(" ", column!)), Is.EqualTo(new[] { "0 2" }));
    }

    [TestCase("Object", "GetColumns")]
    [TestCase("Object", "GetRows")]
    [TestCase("ObjectCollection", "GetColumns")]
    [TestCase("ObjectCollection", "GetRows")]
    public void AVariableOfObjectsTakesVectorsOfAnyKindTest(string type, string activity)
    {
        var run = JobRun.Of($"Job:TestJob(MatrixSparse:sparse, Matrix:dense) {{ {type}:a = Matrix.{activity}(sparse); {type}:b = Matrix.{activity}(dense); }}")
            .Start(Diagonal(), (WitMatrix<double>)new double[,] { { 1, 2 }, { 3, 4 } }).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(((System.Collections.IEnumerable)run["a"]!).Cast<object>(), Has.Exactly(2).InstanceOf<WitVectorSparse<double>>());
        Assert.That(((System.Collections.IEnumerable)run["b"]!).Cast<object>(), Has.Exactly(2).InstanceOf<WitVector<double>>());
    }

    [TestCase("GetRows")]
    [TestCase("GetColumns")]
    public void VectorsOfTheOtherKindAreNotDroppedInSilenceTest(string activity)
    {
        var run = JobRun.Of($"Job:TestJob(MatrixSparse:m) {{ VectorCollection:dense = [[9, 9]]; dense = Matrix.{activity}(m); }}").Start(Diagonal()).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("dense"));
    }

    #endregion

    #region Tools

    private static WitMatrixSparse<double> Diagonal()
    {
        return WitMatrixSparse<double>.Create(2, 2, [(0, 0, 1.0), (1, 1, 2.0)]);
    }

    private static JobRun Sparse(string activity, params object?[]?[] tuples)
    {
        return JobRun.Of($"Job:TestJob(TupleCollection:data) {{ MatrixSparse:m = {activity}(2, 2, data); }}").Start((object)tuples.ToList());
    }

    private static string Refusal(JobRun run)
    {
        run.Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));

        return run.Status.Message!;
    }

    private static string Text(JobRun run)
    {
        var matrix = (WitMatrixSparse<double>)run["m"]!;

        return string.Join(" | ", Enumerable.Range(0, matrix.RowCount).Select(row =>
            string.Join(" ", Enumerable.Range(0, matrix.ColumnCount).Select(column => matrix[row, column].ToString(System.Globalization.CultureInfo.InvariantCulture)))));
    }

    #endregion
}
