# OutWit.Controller.Matrices

An OmnibusCloud controller that provides matrix and vector operations optimized for distributed computing.

## Overview

This controller adds support for dense and sparse matrix/vector types along with operations commonly used in scientific computing, machine learning, and data processing. Operations are designed to work efficiently with the OmnibusCloud distributed computing infrastructure.

## Dependencies

- `OutWit.Controller.Variables` (version 1.0.0 or higher)

## Variable Types

### Matrix Types

| Type | Script Name | Description |
|------|-------------|-------------|
| Matrix | `Matrix` | Dense matrix of double values |
| MatrixSparse | `MatrixSparse` | Sparse matrix (CSR format) |

### Vector Types

| Type | Script Name | Description |
|------|-------------|-------------|
| Vector | `Vector` | Dense vector of double values |
| VectorSparse | `VectorSparse` | Sparse vector |

### Collection Types

| Type | Script Name | Description |
|------|-------------|-------------|
| VectorCollection | `VectorCollection` | Collection of dense vectors |
| VectorSparseCollection | `VectorSparseCollection` | Collection of sparse vectors |

## Activities

> Script names use dot notation for grouped operations — `Matrix.RowCount`, not `MatrixRowCount`. The Gustavson operation lives at the top level as `GustavsonMultiply`.

### Constructors

| Activity | Signature | Description |
|----------|-----------|-------------|
| `Matrix` | `Matrix(rows, cols, data)`, `Matrix(rows, cols)` or `Matrix(data)` | Create a dense matrix; every row of `data` has to be as long as the first |
| `MatrixSparse` | `MatrixSparse(rows, cols, data)` or `MatrixSparse(matrix)` | Create a sparse matrix from tuples: `[row index, row]` for whole rows, or `[row, column, value]` for elements. What is not given is zero |
| `Matrix.FromRows` | `Matrix.FromRows(rows, cols, data)` | Put the rows of a distributed product together: `[row index, row]` in any order. A missing row is an error |
| `Vector` | `Vector(data)`, `Vector(data, "Row" or "Column")` or `Vector(size)` | Create a dense vector |
| `VectorSparse` | `VectorSparse(vector)` | Copy a sparse vector |
| `VectorCollection` | `VectorCollection(vectors)` | Wrap dense vectors |
| `VectorSparseCollection` | `VectorSparseCollection(vectors)` | Wrap sparse vectors |

Row and column numbers start at 0. A number outside of the matrix, and a row or an element given twice, are errors.
`Matrix(data)` takes the vectors of a collection as rows, also when they are columns.

### Matrix Information

| Activity | Signature |
|----------|-----------|
| `Matrix.RowCount` | `Matrix.RowCount(matrix) -> Int` |
| `Matrix.ColumnCount` | `Matrix.ColumnCount(matrix) -> Int` |

### Row/Column Access

| Activity | Signature |
|----------|-----------|
| `Matrix.GetRow` | `Matrix.GetRow(matrix, index) -> Vector or VectorSparse` |
| `Matrix.GetRows` | `Matrix.GetRows(matrix)` or `Matrix.GetRows(matrix, indices) -> VectorCollection or VectorSparseCollection` |
| `Matrix.GetColumn` | `Matrix.GetColumn(matrix, index) -> Vector or VectorSparse` |
| `Matrix.GetColumns` | `Matrix.GetColumns(matrix)` or `Matrix.GetColumns(matrix, indices) -> VectorCollection or VectorSparseCollection` |

A dense matrix gives dense vectors, a sparse one sparse vectors.

### Sparse Operations

| Activity | Signature |
|----------|-----------|
| `GustavsonMultiply` | `GustavsonMultiply(rowIndex, row, matrix) -> Tuple` |

Multiplies one row of a first matrix by the whole second one. The result is the tuple `[rowIndex, numbers]`: the index as it
was given and the row of the product as plain numbers, one for every column of `matrix`. The row has to have as many
elements as `matrix` has rows.

Annotated `[CanRunInParallelOnClient(true)]` — safe to schedule in parallel branches of the same job.

## Usage Examples

These examples assume `matrix` and `vector` variables have already been populated upstream (e.g. by another activity that produces them, or by job parameters). Matrices ships sample `.smat` files via the consumer build's asset resolver into `<module>/Resources/`; how a consumer surfaces those into a typed `MatrixSparse` is application-specific.

### Reading dimensions and rows

```
Job:Inspect(MatrixSparse:matrix)
{
    Int:rows = Matrix.RowCount(matrix);
    Int:cols = Matrix.ColumnCount(matrix);

    VectorSparse:firstRow = Matrix.GetRow(matrix, 0);
}
```

### Iterating rows

```
Job:ProcessRows(MatrixSparse:matrix)
{
    Int:rowCount = Matrix.RowCount(matrix);
    IntCollection:indices = Int.Range(0, rowCount);

    VectorSparseCollection:results;
    results = Transform.ForEach(idx in indices) => Matrix.GetRow(matrix, idx);
}
```

### Distributed sparse multiply (A × B, row-parallel)

```
Job:DistributedMultiply(MatrixSparse:A, MatrixSparse:B)
{
    Int:rows = Matrix.RowCount(A);
    Int:columns = Matrix.ColumnCount(B);

    IntCollection:rowIndices = Int.Range(0, rows);
    VectorSparseCollection:rowsOfA = Matrix.GetRows(A);
    TupleCollection:tasks = Zip(rowIndices, rowsOfA);

    ~ One row of A is multiplied in each task, on the node the task lands on ~
    TupleCollection:results = Grid.ForEach(task in tasks) => GustavsonMultiply(task.Item1, task.Item2, B);

    MatrixSparse:product = Matrix.FromRows(rows, columns, results);
}
```

This is the bundled script `GustavsonMultiplyDistributed`. Every task carries the whole of `B`, and the rows of the product
come back as dense numbers: for large matrices mind the traffic.

### Gustavson row multiply, single-machine

```
Job:GustavsonExample(MatrixSparse:matrix)
{
    VectorSparse:row = Matrix.GetRow(matrix, 0);
    Tuple:result = GustavsonMultiply(0, row, matrix);
}
```

## Benchmarking

The `MatrixGustavsonMultiply` activity includes built-in benchmarking support:
- Unit: `gustavson-op@v1`
- Measures operations per second
- Uses the same two test matrices on every node (the `.smat` files of the module)

This allows OmnibusCloud to optimally distribute matrix operations based on node performance.

## Project Structure

```
OutWit.Controller.Matrices/
  Variables/           - Matrix and vector variable wrappers
  Collections/         - Vector collection wrappers
  Activities/          - Activity DTOs (Matrix.RowCount, Matrix.GetRow, GustavsonMultiply, ...)
  Adapters/            - Activity adapters — parse + execute + benchmark hooks
  Interfaces/          - Internal marker interface shared across adapters
  Utils/               - SparseMatrixBuilder (tuples into a matrix), VectorsUtils, exception-message helpers
  Scripts/             - The bundled product scripts
  Resources/           - .smat sample data files auto-staged into <module>/Resources/
                       (Tier-2: also declared as ControllerDataAsset for GH-release fetch)
  build/               - Consumer-side MSBuild .targets shipped inside the nupkg
  WitControllerMatricesModule.cs - Plugin entry point (DI registrations)

OutWit.Controller.Matrices.Model/
  WitMatrix.cs, WitMatrixSparse.cs    - Dense + CSR sparse matrix types
  WitVector.cs, WitVectorSparse.cs    - Dense + sparse vector types
  Interfaces/                          - IWitMatrix<T>, IWitVector<T>, etc.
  Math/                                - SparseGustavson algorithm
```

The Matrices controller depends on `Variables 1.0.0+` for `Int`, `Double`, `IntCollection`, etc.

## Changes

### 1.0.7 (Model 1.0.1, Scripts 1.0.2)

An existing script may fail where it went on, or run where it failed, than with 1.0.6:

- The bundled scripts build their product with `Matrix.FromRows`, which is new. A row that did not come back from a node
  fails the job; it was a row of zeros in the product.
- `GustavsonMultiply` multiplies matrices of any shape. A product with more rows than columns failed. Matrices that do not
  fit fail: when the second had more rows than the first has columns, the rest of it was left out. The row index may be a
  constant.
- `Matrix` refuses rows of different length. When their numbers happened to fill the matrix, they were put in other places.
- `MatrixSparse` refuses a row or an element outside of the matrix, a row longer than it, and a row or an element given
  twice. Such numbers were stored and never seen, and an element of row -1 was put in row 0.
- `Matrix.GetColumns` works on a sparse matrix. It failed. `Matrix.GetRows` and `Matrix.GetColumns` fail when the collection
  is of the other kind of vectors; the collection kept what it had.
- `Matrix(rows, cols)` refuses a size no array can hold. `Matrix(65536, 65536)` had no numbers at all.
- `Grid.ForEach` can distribute `GustavsonMultiply` with a dense second matrix. It failed when the work was planned.
- A sparse matrix that points outside of its own arrays is not read from the wire or a file.

## Data Model (OutWit.Controller.Matrices.Model)

The companion model project provides:
- `IWitMatrix<T>` / `IWitVector<T>` interfaces
- `WitMatrix<T>` / `WitMatrixSparse<T>` implementations
- `WitVector<T>` / `WitVectorSparse<T>` implementations
- `SparseGustavson` algorithm implementation
- MemoryPack serialization support

## Performance Considerations

1. **Sparse vs Dense**: Use sparse types when matrix density is below 10-20%
2. **Row-wise Access**: Sparse matrices use CSR format, row access is O(1)
3. **Column Access**: Column access on sparse matrices is O(nnz), consider transposing
4. **Benchmarking**: Run benchmarks on all node types for optimal task distribution
