# OutWit.Controller.Grid

An OmnibusCloud controller that provides distributed computing capabilities across multiple nodes.

## Overview

This controller enables workload distribution across multiple compute nodes in the OmnibusCloud network. It handles task partitioning, node selection based on capabilities and benchmarks, and result aggregation.

## Dependencies

- `OutWit.Controller.Variables` (version 1.0.0 or higher) — for `Int` / `IntCollection` / `ProcessingOptions` types.

## Activities

### Grid.ForEach

Distributes iteration over a collection across available compute nodes.

```
Grid.ForEach(item in collection) => Transformer(item);
Grid.ForEach(item in collection, options) => Transformer(item);
```

**Parameters:**
- `item` - Iteration variable name
- `collection` - Collection to iterate over
- `options` - Optional `ProcessingOptions` for controlling distribution

**Returns:** Collection of transformed results, in the order the answers were taken, which is not the order of the items

#### What a task carries

A task is the transformer and the variables it names, nothing else: an item under the name of the iteration variable, and
the variables of the script the transformer refers to.

An item that is a list (a tuple, a vector, the row of a matrix; a text is one value) can be used in two ways. `item.Item1`,
`item.Item2`, ... are its elements, and `item` is the list itself. Each goes to the node only when the transformer names it.

```
Job:PairsExample()
{
    Array:names = ["a", "b"];
    Array:sizes = [1, 2];
    TupleCollection:pairs = Zip(names, sizes);

    IntCollection:doubled = Grid.ForEach(pair in pairs) => Transformer(pair.Item2);   ~ the name stays here ~
}
```

#### When a node fails

A node has failed its work when it answers anything but "completed", and when the call to it throws: the line was lost, the
request ran out of time. The rule is the same under both strategies:

- the work goes to the nodes that are left: a batch under `Balanced`, one task under `Queued`;
- the node gets nothing more of this call;
- the call fails when there is work and no node, with the message of the last node that gave one.

So an item that fails for its own reasons takes out one node after another, and the call fails after each of them has tried.
(`Grid.Delegate` stops after three.)
Only a cancel of the job cancels a call. After it nothing more is sent, and what is on its way is not waited for.

#### What a node's answer is held to

A node is not trusted to answer only what it was asked, so Grid checks every answer before a value
joins the results. The rules are the same under both strategies; under `Balanced` an answer is a
node's batch, under `Queued` it is one task.

- **Asked names.** A task asks its node for one value: the one under the return slot Grid gave the
  task's own activity (`return0`, `return1`, ...). The slot is that activity's return reference, so a
  variable of the script is never a second slot, whatever its name: up to 1.3.0 a script or iteration
  variable whose name started with `return` was asked for too and came back as one more value of
  every task. A value is kept when it comes under a slot the answer's tasks asked for, as many times
  as they asked for it. A second value under one slot, and a value under any other name, are left out
  with a warning. A transformer that returns nothing gives its tasks no slot.
- **Refused values.** A typed collection takes a list whole or not at all: one null, or one value of
  another type than its elements, and the collection keeps what it had. So a value the return
  collection would refuse is left out as well, with a warning that says how many and why (null, or
  the type that came and the type that was expected). The first value under a slot is that task's
  answer: when it is refused the task has no answer, and a later value under the same slot does not
  stand in for it. A collection of objects (`ObjectCollection`) takes every value, null included. A
  call that is not assigned to a collection has no such rule.
- **Short results.** Leaving a value out never fails a batch and never sends a task again: the
  other values of the answer stand, and the collection comes back shorter than the list of items. The
  same holds for a node that returns fewer values than it had tasks. Results carry no item index, so a
  transformer has to return something that identifies its item, and a script that needs every item
  has to compare what came back with what it sent and run the rest again.
- **Which item a value answers.** A slot is a name, and Grid cannot look into the value under it. A
  node that was given item A and item B may return a result of A under A's slot and a second result
  of A under B's slot: each came under a slot the node was asked for, once, so both are kept. Grid
  knows which item every slot was built for, and a return collection may ask to be told (see *A
  return collection that asks which item a value answers* below). A collection that does not ask
  sees no difference.
- **The loud failure.** After the values are stored, the collection is read back. If it does not hold
  them, the activity fails with a message that names the transformer, the collection, the number of
  values and the element type. With the rules above that should not happen; it is there so that a
  script never goes on with an empty collection, or with the values of an earlier call, when the
  collection and the check disagree. The collection is read back, and the engine's own answer is not
  relied on, because an engine before `OutWit.Engine.Data` 1.1.6 reports a refused list as taken.
- **Nothing to store.** A call that is not assigned (`Grid.ForEach(...) => Activity(...);`), a call
  assigned to a variable that is not a collection, and a transformer that returns nothing store
  nothing and fail nothing, as before.

A warning names the node by the status that came back with the answer. Without copies the server
may give a batch to another node than the one it was planned for; when the status does not say who
ran it, the warning names the planned node and says so.

#### A return collection that asks which item a value answers

A controller that compares the copies of an item (`Grid.Replicas`) counts the results of an item as
the answers of different machines. That holds only when every result it counts for item A was
returned for a task of item A. Grid cannot check that: it would have to look into the value. A node
that holds a task of A and a task of B can return two results of A, one under each slot, and the
controller would count one machine twice. So Grid tells the controller what it does know: the item
each kept value was returned for.

**The convention.** When the variable a `Grid.ForEach` call returns into has a public instance
method

```csharp
public void OnGridAnswer(object? item, object? value)
```

Grid calls it once for every value it keeps, before the value joins the results.

- `item` is the element of the call's collection that the task was built from: the same object (a
  value type comes boxed). An item that is a list reaches its task as `item.Item1`, `item.Item2`,
  ...; the collection is told the list itself. Every copy of an item has a slot of its own and is
  told with the same item.
- `value` is the value as it joins the results: the same object.

Grid does nothing with the call, and the method returns nothing. What the controller makes of the
pair is the controller's: it can remember it and, when it reads its results, refuse a value that
answers another item than the one it was returned for.

**When the method is called, and when not.**

- It is called for a value that is kept: the value came under a slot the answer's tasks asked for,
  not once too often, and the collection would take it.
- It is not called for a value that is left out (a name nobody asked for, a second value under a
  slot, a value the collection would refuse), nor for a copy that was dropped.
- Nothing a failed batch returned is told. Its tasks are sent to other nodes and keep their slots,
  so the value that finally comes for a task is told then, once, with the same item.
- Being told is not being stored. A value is told when it is kept; a call that fails afterwards
  may store nothing.
- A collection without such a method is not asked, and its call runs exactly as before. `Grid.Delegate`
  has no items and tells nobody.

**How the method is found.** By reflection, by its name and its exact signature, once a call. There
is no interface to implement, and that is on purpose: Grid is a host-only module, while a
controller's variable classes are loaded on the nodes too. A type of Grid's on such a class would not
load on a node, where Grid is not installed. A public method named `OnGridAnswer` with any other
signature (other parameter types, another number of them, a return value, a static method) is taken
for a mistake: one warning a call, and the method is not called. A method that is not public is not
looked at.

**When the method throws.** It is the controller's code, and it may throw. The value is kept all
the same and the other values are still told. One warning a call says how many times the method
threw and names the type of the first exception. A value the method threw for was not told, so a
controller that needs every pair must not throw. An `OutOfMemoryException` is the one exception Grid
does not hold back.

**Threads.** Under `Balanced` the calls come one after another. Under `Queued` an answer is held in
the loop of the node that gave it, so the method may be called from several threads at once. Grid
puts no lock around it: the method has to be safe for that itself.

**Where the items are kept.** On the host, beside the tasks, and only for a collection that asks.
Nothing of them is sent to a node: a task is built and sent exactly as for any other collection.

**What a controller can conclude, and what it cannot.** A controller that counts a value for item
A only when the value was told with item A, and itself finds that the value speaks of A, knows that
the values it counts for A were returned for different tasks of A. Grid keeps the tasks of one
item on different machines (see `Grid.Replicas`), so those values came from different machines. It
does not learn which machine returned a value. A machine is still what the platform knows as a node:
different machines are not necessarily different owners. And being told says nothing about whether
a value is right.

```csharp
[Variable("AnswerCollection")]
public sealed class WitVariableAnswerCollection : WitCollection<Answer>
{
    // The item each answer was returned for. Answers are told apart by reference: two equal
    // answers of two machines are two entries.
    private readonly ConcurrentDictionary<Answer, object?> m_items = new(ReferenceEqualityComparer.Instance);

    // Grid: once for every value it keeps; under Queued from several threads at once.
    public void OnGridAnswer(object? item, object? value)
    {
        if (value is Answer answer)
            m_items[answer] = item;
    }

    // The controller, when it compares the copies of a question: an answer counts for the
    // question only when it names the question and was returned for a task of that question.
    public bool CountsFor(Answer answer, Question question)
    {
        return answer.QuestionId == question.Id
               && m_items.TryGetValue(answer, out object? item)
               && ReferenceEquals(item, question);
    }

    // Clone() and the rest of a collection variable, as for any other.
}
```

What the collection remembers is its own state, on the variable the script's pool holds: a copy of
the variable carries it only when the class copies it.

### Grid.Delegate

Runs a **single** activity on the **one most-suitable** (fastest compatible) node and
returns its result — `Grid.ForEach` without the iteration. Use it for an inherently
**sequential / heavy** step that cannot be fanned out (e.g. a physics-simulation bake)
and must run once on a capable worker before the rest of the job distributes.

```
result = Grid.Delegate => Activity(args);
result = Grid.Delegate(options) => Activity(args);
Grid.Delegate => Activity(args);            ~ procedural: no return value ~
```

**Parameters:**
- `options` - Optional `ProcessingOptions` (node selection)

**Returns:** the delegated activity's single result (or nothing, if it is not a function)

Like `Grid.ForEach`, node compatibility is keyed off the delegated activity's type, and
only the variables that activity actually references are forwarded to the node. The single
task is allocated to the fastest compatible node via the same `WitGridTaskAllocator`; the fastest is
the one with the fastest place, where nodes say how many they have (see *How a plan is made*).

When that node fails, the next fastest gets the task (see *When a node fails*): one bad machine does not end the job. Three
nodes may try, one after another. A step that failed on three machines fails for reasons of its own, and the job fails with the
number of nodes that tried and the message of the last one. A long step that fails at its end therefore costs its time up to
three times. `maxClients` lowers the number and does not raise it: with `ProcessingOptions("Balanced", 1)` there is one attempt.

The node is asked for one value, under the return slot Grid gave the delegated activity; a
variable of the script is never asked for, whatever its name. The result is the value that comes
back under that slot: a value under any other name, and a second value under the slot, are left
out with a warning (up to 1.3.0 the first value a node returned was the result, whatever its name).
When the return variable does not take the value (a typed variable refuses a value of another
type, and a variable of a value type refuses null), the variable keeps the value it had and a
warning says which kind of value came and which was expected. The job does not fail for it: a
script that must not go on with the old value has to check the variable itself.

### Grid.Replicas

Builds the options of a `Grid.ForEach` call whose selected items run more than once, as
optional redundancy for reliability. It runs on the host and needs nothing on the nodes.

```
ProcessingOptions:checked = Grid.Replicas(2, 0.05);   ~ 5 % of the items run twice ~
ProcessingOptions:all = Grid.Replicas(2);             ~ every item runs twice ~
results = Grid.ForEach(item in items, checked) => Transformer(item);
```

**Parameters:**
- `copies` - How many times a selected item runs, from 1 to 3
- `share` - Optional share of the items that are selected, from 0 to 1 (rounded up to a whole item); all of them when omitted

**What it guarantees:**
- The executions of one item run on **different machines** within the call, also after a node fails and its work moves. One computer registered under two accounts counts once. Different machines are not necessarily different owners.
- The platform picks the items at random and shuffles the tasks, so a node cannot tell whether the item it holds also runs elsewhere. Selected and unselected items must be in one call for that to hold: two calls reveal which is which.
- With too few machines an item gets fewer copies. A job fails only when an item that no machine has run has no machine left to run it.
- An execution whose value is left out (see *What a node's answer is held to*) is not run again. Its machine still counts as holding the item, because it has run it, so no other copy of that item is placed there. The item then comes back with fewer results than it had copies, or with none: the controller that compares the copies has to treat that as it treats a missing answer.

**What it does not do:**
- It does not compare results. `results` is a flat list with one entry per execution, in no particular order, so the transformer has to return something that identifies its item. The controller compares; the platform does not vote. What the platform can add is which item each entry was returned for: a return collection may ask to be told (see *A return collection that asks which item a value answers*), and without that a node that holds two items can pass a second result of one as the result of the other.
- It does not speed anything up: the copies are extra work.

Only the `Balanced` strategy supports copies; `Queued` reports an error. Copies are set in a script, because these options are not sent through SDK job parameters. A call with copies uses this cloud's own nodes only.

## How It Works

1. **Node Discovery**: Finds compatible nodes based on activity requirements
2. **Task Building**: Creates tasks for each item in the collection
3. **Task Allocation**: Distributes tasks across nodes using benchmark data (see *How a plan is made*)
4. **Parallel Execution**: Runs tasks on all nodes simultaneously
5. **Result Aggregation**: Collects and combines results

### How a plan is made

Under `Balanced` the whole call is planned once, before anything is sent.

- The longest tasks come first, and each goes to the node that would finish it earliest. How long a task takes is the
  transformer's estimate of its work over the node's benchmark rate.
- Nodes are then left out, the slowest first, as long as the call takes at most 2 % longer than with all of them. That is
  2 % for all the nodes together.
- A node that has no benchmark for the transformer yet, or one that is no number, counts as the slowest measured one. A rate
  of zero says that the benchmark could not run there: such a node gets a task only when no other may take it.
- When no task has an estimate (they are all zero), the tasks count as equal. A task whose estimate is no number counts as
  the longest one.

**Nodes that work on several tasks at once.** A transformer that runs its tasks side by side can say how many a node takes: its
benchmark puts the number into the result's own values (`Custom`), under `places`, as a whole number from 1 up in plain
digits. The rate stays that of the whole node with all its places at work. The plan then counts places:

- A task gets the speed of one place (the rate over the number of places), and waits only when all places are taken. So a few
  tasks go to the nodes with the fastest places, not to the one with the highest rate in all: one task on a node of 32 places
  at 1 a second takes as long as if the other 31 were not there. For many tasks the two plans are the same.
- Of nodes within 2 % of each other the emptier one gets the task, for a place beside empty ones is rather faster than the
  rate of the full node says. Few tasks are therefore not packed into one node that could hold them all.
- When some nodes of a call say the number and others do not (an older version of the controller), those that do not are
  planned with places as slow as the slowest known.
- When none says it, each node is one worker with its whole rate, and every plan is the one Grid 1.4.1 made.

A host that gives a node work of several calls at once may say with it how many tasks this call may put there: `limit`, in the
same form. The plan keeps to it as long as another node may take the task, even a much slower one, because the other places of
the node are not this call's. Tasks that no node may take are dealt as if nothing had been said: a limit never makes a call fail.

The number is what the node does, so an activity without `[CanRunInParallelOnClient]` has one place. A number that is not a
whole one from 1 up counts as not said, and so does one beside a benchmark that did not run.

## Usage Examples

### Basic Distributed Processing

```
Job:DistributedExample()
{
    IntCollection:numbers = Int.Range(1, 1001);
    IntCollection:results;
    
    results = Grid.ForEach(n in numbers) => ExpensiveCalculation(n);
}
```

### With Processing Options

```
Job:ConfiguredDistribution()
{
    IntCollection:data = Int.Range(1, 10001);
    IntCollection:results;
    
    ProcessingOptions:opts = ProcessingOptions("Queued", 8);
    
    results = Grid.ForEach(item in data, opts) => ProcessItem(item);
}
```

### Processing Matrix Rows

```
Job:MatrixProcessing(MatrixSparse:matrix)
{
    Int:rows = Matrix.RowCount(matrix);
    IntCollection:rowIndices = Int.Range(0, rows);
    VectorSparseCollection:processedRows;

    processedRows = Grid.ForEach(idx in rowIndices) => Matrix.GetRow(matrix, idx);
}
```

## Processing Options

`ProcessingOptions(strategy)` or `ProcessingOptions(strategy, maxClients)`:

| Parameter | Description |
|-----------|-------------|
| `strategy` | `"Balanced"` (pre-allocate, the default) or `"Queued"` (pull-based) |
| `maxClients` | How many nodes the call may use at most. From server 3.0.0 on these are the fastest ones for the transformer; an older server takes the first ones of its own list, whatever their speed |

Whether a node may run the tasks of its batch at once is not an option of the call. The transformer's class says it, with
the attribute `[CanRunInParallelOnClient]`.

### Strategy: Balanced

Work is pre-calculated and distributed based on node benchmarks. Best for:
- Predictable workloads
- Stable node availability
- Minimizing total completion time

### Strategy: Queued

Nodes pull tasks from a central queue. Best for:
- Unpredictable task durations
- Dynamic node availability
- Self-balancing workloads

Every task is its own request, and its answer is held to the same rules as a batch's under
`Balanced` (see *What a node's answer is held to*): the value under the task's own slot, once, when
the return collection would take it. A task whose node fails goes back to the queue for another node
(see *When a node fails*). When no node is left, the values kept so far are stored and the activity
is reported as failed. Copies (`Grid.Replicas`) are not supported.

## Changes

### 1.5.0

- **Nodes with places.** A benchmark may say how many tasks a node works on at once, and few tasks go to the fastest places (see
  *How a plan is made*). `Grid.Delegate` gives its one task to the node with the fastest place. Plans change only for
  activities whose benchmark says the number.
- **A limit of tasks for a node.** A host whose nodes work for several calls at once may say how many tasks a call may give a
  node. Without it nothing changes.

### 1.4.1

An existing script may end otherwise, or give its work to other machines, than with 1.4.0:

- **Plans use more of the fleet.** Leaving nodes out could cost 2 % for each of them, and the loss added up: 2 fast and 12 slow
  machines were planned as 2 and took 18 % longer than they had to, 100 equal machines as 50. It now costs 2 % in all.
- A call whose estimated time on a node was below 100 ns - typically one whose transformer gives no estimate and has a high
  rate - went to one node. It is shared. So is a call whose tasks all have an estimate of zero.
- A plan of more than 29,000 years failed the job. It is only an estimate, and is planned.
- A node that reports an infinite rate got every task, and one that reports no number failed the plan. Both count as not
  measured.
- Under `Queued` the first node that failed ended the call, and a call that threw lost every value. The task goes to another
  node now.
- A timeout in the call to a node passed for a cancel: the script went on with the old values and the job completed. It is a
  node that failed.
- A batch that came back neither completed nor failed was taken for done, and its items were missing without a word. It goes to
  another node.
- After a cancel `Queued` sent the rest of the queue, and `Balanced` could send the work of all nodes once more. Nothing is
  sent.
- `Grid.Delegate` tries the next fastest node when one fails, three nodes at most. The job used to fail with the first.
- An item that is a list is there under its own name; a transformer that named it failed. Of its elements only those the
  transformer names are sent.
- The copies that have no machine left are reported in one line, not in one line each.

## Project Structure

```
OutWit.Controller.Grid/
  Activities/          - Grid.ForEach + Grid.Delegate DTOs
  Adapters/            - WitActivityAdapterGridForEach (fan-out) + WitActivityAdapterGridDelegate (single node)
  Builders/            - WitGridTaskBuilder — per-task variable scoping + work estimate (BuildTasks fan-out / BuildTask single)
  Interfaces/          - Internal marker interface shared with adapters
  Utils/               - GridReassignment (Balanced: allocate, run, reassign a failed node's tasks), GridQueue (Queued: the same, one task at a time),
                         ProcessingUtils (node requests, whether a node did the work),
                         GridAnswers (what a task asks for, what is kept of an answer), GridValueRule (what the return collection takes),
                         GridAnswerListener (a return collection that asks which item a value answers), exception-message helpers
  Properties/          - Localized error strings (Resources.resx)
  build/               - Consumer-side MSBuild .targets shipped inside the nupkg
  WitControllerGridModule.cs - Plugin entry point (DI registrations)

OutWit.Controller.Grid.Model/
  WitGridTask.cs            - Per-task (activity + variables + estimated work)
  WitGridTaskGroup.cs       - A node's queue of tasks + rate / ETA accounting
  WitGridTaskAllocator.cs   - LPT-greedy schedule + "minimize node count" heuristic, keeps copies of an item apart
  WitGridReplicaPlanner.cs  - Which items run more than once, and the shuffled order of the executions
```

Neither the Grid.ForEach nor the Grid.Delegate activity is MemoryPack-serialised — Grid is host-only (only `IWitControllerHost`, not `IWitControllerNode`), so these activities stay on the host and only their inner transformer crosses the wire per task. See the comment on `WitActivityGridForEach` for the design rationale.

## Architecture

```
Grid.ForEach
    |
    v
[Task Builder] --> Creates WitGridTask for each item
    |
    v
[Node Manager] --> Finds compatible nodes via IWitNodesManager
    |
    v
[Task Allocator] --> Distributes tasks based on benchmarks
    |
    v
[Parallel Execution] --> Sends tasks to nodes
    |
    v
[Result Aggregation] --> Combines results into output collection
```

## Requirements for Transformer Activities

Activities used with Grid.ForEach should:

1. Have `[Requirement*]` attributes if they need specific capabilities
2. Implement benchmarking for optimal task allocation
3. Be serializable for network transfer

## SDK Limitations

When using the dev-time OmnibusCloud SDK:
- There are no compute nodes: a script with `Grid.ForEach` or `Grid.Delegate` compiles, and the call fails with "no compatible
  nodes are available"
- To run one in a test, give the engine a nodes manager over the in-process node, as the tests of this controller do
  (`Mock/MockNodesManager.cs`)
- Use the full OmnibusCloud runtime for actual distributed computing
