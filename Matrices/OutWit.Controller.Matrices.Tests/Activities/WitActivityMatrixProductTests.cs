using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Matrices.Model.Interfaces;
using OutWit.Controller.Matrices.Tests.Mock;
using OutWit.Controller.Matrices.Tests.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Matrices.Tests.Activities;

/// <summary>
/// The bundled product scripts as they are shipped, on matrices of every shape: the product is the
/// right one, matrices that do not fit are refused, and a row that a node did not return fails the
/// job instead of becoming zeros.
/// </summary>
[TestFixture]
public sealed class WitActivityMatrixProductTests
{
    #region Constants

    private const string DISTRIBUTED = "GustavsonMultiplyDistributed";

    private const string SERVER_ONLY = "GustavsonMultiplyServerOnly";

    #endregion

    #region Fields

    private MockNodesManager m_nodes = null!;

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        m_nodes = new MockNodesManager();
        WitEngineSdk.Instance.Reload(Guid.NewGuid(), m_nodes, false, new TestLog());
    }

    [SetUp]
    public void Setup()
    {
        m_nodes.Answers = null;
    }

    #endregion

    #region Shapes Tests

    [Test]
    public void AProductOfAnyShapeIsRightTest([Values(DISTRIBUTED, SERVER_ONLY)] string script, [Values("12x4x3", "3x4x12", "5x1x5", "1x6x1", "7x7x7")] string shape)
    {
        int[] sizes = shape.Split('x').Select(int.Parse).ToArray();

        IWitMatrix<double> left = Matrix(script, sizes[0], sizes[1], seed: 1);
        IWitMatrix<double> right = Matrix(script, sizes[1], sizes[2], seed: 2);

        var run = Run(script, left, right);

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);

        var product = (WitMatrixSparse<double>)run["resultMatrix"]!;
        var expected = left.ToMathNetMatrix() * right.ToMathNetMatrix();

        Assert.That((product.RowCount, product.ColumnCount), Is.EqualTo((expected.RowCount, expected.ColumnCount)));
        for (int row = 0; row < product.RowCount; row++)
        {
            for (int column = 0; column < product.ColumnCount; column++)
                Assert.That(product[row, column], Is.EqualTo(expected[row, column]).Within(1e-9), $"[{row}, {column}]");
        }
    }

    [Test]
    public void MatricesThatDoNotFitAreRefusedTest([Values(DISTRIBUTED, SERVER_ONLY)] string script, [Values(2, 5)] int rightRows)
    {
        var run = Run(script, Matrix(script, 4, 3, seed: 1), Matrix(script, rightRows, 4, seed: 2));

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain($"has 3 element(s) and the matrix {rightRows} row(s)"));
    }

    [Test]
    public void AMatrixWithoutRowsHasAProductWithoutRowsTest()
    {
        var run = Run(DISTRIBUTED, WitMatrixSparse<double>.Create(0, 3, []), Matrix(DISTRIBUTED, 3, 2, seed: 2));

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(((WitMatrixSparse<double>)run["resultMatrix"]!).RowCount, Is.Zero);
    }

    [Test]
    public void ADenseMatrixIsPlannedAndMultipliedOverTheGridTest()
    {
        var run = JobRun.Of("""
            Job:TestJob(Matrix:left, Matrix:right)
            {
                VectorCollection:rows = Matrix.GetRows(left);
                TupleCollection:tasks = Zip([0, 1, 2], rows);
                TupleCollection:result = Grid.ForEach(task in tasks) => GustavsonMultiply(task.Item1, task.Item2, right);
                MatrixSparse:product = Matrix.FromRows(3, 2, result);
            }
            """).Start(Matrix(SERVER_ONLY, 3, 4, seed: 1), Matrix(SERVER_ONLY, 4, 2, seed: 2)).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
    }

    #endregion

    #region Lost Rows Tests

    [Test]
    public void ARowThatDoesNotComeBackFailsTheJobTest()
    {
        m_nodes.Answers = variables => variables.Where(variable => !Equals(RowOf(variable), 1)).ToList();

        var run = Run(DISTRIBUTED, Matrix(DISTRIBUTED, 3, 3, seed: 1), Matrix(DISTRIBUTED, 3, 3, seed: 2));

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("1 of 3 rows are missing: 1."));
    }

    private static object? RowOf(IWitVariable variable)
    {
        return (variable.Value as object?[])?[0];
    }

    #endregion

    #region Literal Tests

    [Test]
    public void TheRowIndexMayBeAConstantTest()
    {
        var run = JobRun.Of("""
            Job:TestJob(MatrixSparse:matrix)
            {
                VectorSparse:row = Matrix.GetRow(matrix, 0);
                Tuple:product = GustavsonMultiply(7, row, matrix);
            }
            """).Start(Matrix(DISTRIBUTED, 2, 2, seed: 1)).Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(((IReadOnlyList<object?>)run["product"]!)[0], Is.EqualTo(7), "the index goes into the result as it is");
    }

    #endregion

    #region Tools

    private static JobRun Run(string script, params object[] matrices)
    {
        string text = File.ReadAllText(RepositoryFiles.PathOf("Matrices", "OutWit.Controller.Matrices", "Scripts", $"{script}.wit"));

        return JobRun.Of(text).Start(matrices).Finish();
    }

    private static IWitMatrix<double> Matrix(string script, int rows, int columns, int seed)
    {
        return script == DISTRIBUTED
            ? MatrixUtils.RandomMatrixSparse(rows, columns, 0.4, seed)
            : MatrixUtils.RandomMatrix(rows, columns, seed);
    }

    #endregion
}
