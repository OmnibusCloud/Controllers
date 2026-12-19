# OutWit.Controller.Special

An OmnibusCloud controller that provides control flow and execution management activities.

## Overview

This controller adds programming constructs like loops, conditionals, parallel execution, and debugging utilities to OmnibusCloud jobs. It enables complex workflow logic within distributed computing tasks.

## Dependencies

- `OutWit.Controller.Variables` (version 1.0.0 or higher)

## Activities

### Control Flow

| Activity | Description |
|----------|-------------|
| `If(condition)`, `If(left op right)` | Conditional execution |
| `Loop(count)` | Repeat a block a number of times; a count of 0 runs nothing |
| `ForEach(item in collection)` | Iterate over a collection |
| `Break` | Leave the loop around |
| `Continue` | Go to the next pass of the loop around |

### Parallel Execution

| Activity | Description |
|----------|-------------|
| `Parallel.Invoke` | Run the activities of a block side by side |
| `Parallel.ForEach(item in collection)` | Run a block for every item, the items side by side |

### Transform Operations

| Activity | Description |
|----------|-------------|
| `Transform.ForEach(item in collection) => Activity(item)` | Transform each item, collect the results |
| `Zip(first, second, ...)` | Combine collections element by element into tuples |

### Execution Control

| Activity | Description |
|----------|-------------|
| `Invoke` | Run a block of activities |
| `Delay(ms)` | Run a block after a delay |
| `Timer(intervalMs)`, `Timer(intervalMs, limitMs)` | Run a block again and again |
| `Pause(ms)`, `Pause(ms, message)` | Wait |
| `Return(values)` | Hand values to whoever runs the job |

### Debugging

| Activity | Description |
|----------|-------------|
| `Trace(message)`, `Trace(message, true)` | Output a message; with `true` fail the job after it |

## Semantics

**Comparisons.** `If` takes `==`, `!=`, `<`, `<=`, `>`, `>=` between two values, and `&&`, `||` between two `Bool`. Two
numbers are compared by value, whatever types they have: `x == 10` holds for a `Double` of 10. A constant is read in
the type of the variable beside it, so `x == 0.1` holds for a `Float` set to 0.1. With a number that is none (NaN) only
`!=` is true. Other values are equal only when they are of the same type. A condition that cannot be read, such as a name
that does not exist, is false.

**There is no arithmetic.** A calculation is an activity of a controller.

**Break and Continue** speak of the nearest loop around them: `Loop`, `ForEach`, `Parallel.ForEach` or `Timer`. An `If`,
`Invoke` or `Delay` between them and the loop is left at once. In `Parallel.ForEach` and in a `Timer`, `Break` lets no new iteration begin,
and those that run go to their end; `Continue` ends its own iteration.

**Variables of a block.** A variable declared in the block of `Parallel.ForEach` belongs to one iteration. One declared around
the block is shared by all of them. In the other loops a variable declared without a value keeps that of the pass before.

**Items that are lists.** When an item of a collection is itself a list (a tuple, a vector), the block finds its elements as
`item.Item1`, `item.Item2`, ...

**Transform.ForEach** stores its results or fails. A typed collection takes a list whole or not at all: when one value is null
or of another type, the job fails with the number of that value. A call that returns into nothing, or into a variable
that is not a collection, stores nothing.

**Zip** goes by the first collection: it must not be longer than the others, and what the others have beyond it is left out.

**Timer.** The interval is at least 1 ms. An iteration that takes longer than the interval runs beside the next one. The timer
is over when its last iteration is, and an iteration that fails fails the timer. Without a limit it runs until `Break`, a
failure or a cancel.

**Return** does not end the job: the activities after it still run, and the last `Return` counts.

## Usage Examples

### Conditional Execution

```
Job:ConditionalExample()
{
    Int:value = 42;
    Bool:result = false;

    If(value > 10)
    {
        result = true;
        Trace("Value is greater than 10");
    }
}
```

### Loop Iteration

```
Job:LoopExample()
{
    Loop(10)
    {
        Trace("one more pass");
    }
}
```

### ForEach Over Collection

```
Job:ForEachExample()
{
    IntCollection:numbers = Int.Range(1, 5);

    ForEach(item in numbers)
    {
        If(item == 3) { Continue; }
        Trace(item);
    }
}
```

### Parallel Execution

```
Job:ParallelExample()
{
    Int:result1 = 0;
    Int:result2 = 0;

    Parallel.Invoke
    {
        result1 = ExpensiveCalculation1();
        result2 = ExpensiveCalculation2();
    }
}
```

### Transform with Arrow Syntax

```
Job:TransformExample()
{
    IntCollection:input = Int.Range(1, 10);
    IntCollection:output;

    output = Transform.ForEach(x in input) => MultiplyByTwo(x);
}
```

### Delayed Execution

```
Job:DelayedExample()
{
    Trace("Starting");

    Delay(5000)
    {
        Trace("Executed after 5 seconds");
    }
}
```

### Return Values

```
Job:ReturnExample(Int:input)
{
    Int:result = MultiplyByTwo(input);

    Return(result);
}
```

## Changes

### 1.0.5

An existing script may take another way or end otherwise than with 1.0.4:

- `If` compares numbers by value. Up to 1.0.4 it compared them by type: `x == 10` was false for a `Double`, `Long`, `Float`,
  `Decimal` or `Byte` of 10, `x != 10` was true, and `x > 5` failed the job. A script with such a comparison now takes the
  other branch, or runs where it failed.
- `If` with NaN: `<`, `<=` and `==` (with another NaN) were true, and are false. A residual that is not a number no longer
  passes for a small one.
- A variable declared in the block of `Parallel.ForEach` is each iteration's own. It was one for all of them, and iterations
  read each other's values. A script that collected a result in such a variable has to declare it around the block.
- `Break` and `Continue` in `Parallel.ForEach` and in a `Timer` act on that loop. They used to act on the loop around it, and
  nothing stopped the parallel loop or the timer itself.
- Activities after `Break` or `Continue` in an `If`, an `Invoke` or a `Delay` do not run. They did, up to the end of the block.
- `Transform.ForEach` fails the job when its collection does not take the results. It went on with the values the collection
  had before. It can be reached more than once: the second time used to fail.
- A `Timer` waits for its iterations, so it takes longer when the last of them does, and the job fails when one of them
  fails. An interval below 1 ms and a limit that cannot be read (a `Long` variable, a misspelt name) are errors; they
  meant a timer without an end.
- `Loop(0)` runs nothing. It failed.

Not visible to a script: a loop no longer keeps a record of every activity that completed in it, which took about 800
bytes for each until the job ended; a missing parameter of `Zip` and `Return` is named in the error.

## Project Structure

```
OutWit.Controller.Special/
  Activities/          - Activity DTOs (WitActivitySpecialIf, WitActivitySpecialLoop, ...)
                       Note: Invoke/ParallelInvoke DTOs live in OutWit.Engine.Data —
                       this controller ships only the adapters for them.
  Adapters/            - Activity adapters — parse params + run the work
  Interfaces/          - Internal marker interface shared across adapters
  Utils/               - Exception-message helpers (ExceptionsUtils)
  Properties/          - Localized error strings (Resources.resx)
  build/               - Consumer-side MSBuild .targets shipped inside the nupkg
  WitControllerSpecialModule.cs - Plugin entry point (DI registrations)
```

This controller has no companion Model package — control-flow activities don't
carry shared DTOs.

## Creating Custom Control Flow Activities

To create a custom control flow activity:

1. For simple activities: inherit from `WitActivityFunction` or `WitActivityCommand`
2. For composite activities (with body): inherit from `WitActivityComposite`
3. For transform activities (with arrow syntax): inherit from `WitActivityTransform`
4. Add the `[Activity("Name")]` attribute
5. Create an adapter implementing `IWitActivityAdapter<T>`
6. Register in the module with `services.AddActivityAdapter<Activity, Adapter>()`

See existing implementations for reference.
