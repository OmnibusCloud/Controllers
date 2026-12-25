# OutWit.Controller.Grid.Model

Shared data types for the [`OutWit.Controller.Grid`](https://www.nuget.org/packages/OutWit.Controller.Grid) controller: a task, the tasks of one node, the plan that shares a call over the nodes, and the choice of the items that run more than once. They are used on the host only; nothing of them travels to a node.

Lives as a separate NuGet so:

- Cross-controller hosts and external tooling can reference the grid task/allocator types directly without taking the whole controller as a runtime dep.
- The Grid controller package can stay minimal and content-only (DLLs ship in its `content/module/`, not `lib/`).

This package is a transitive dependency when you `dotnet add package OutWit.Controller.Grid` — you don't usually reference it directly unless you're building tooling on top of these types.

## License

MIT. See [LICENSE](https://github.com/OmnibusCloud/Controllers/blob/main/LICENSE).
