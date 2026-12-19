using System.Runtime.CompilerServices;

// The settlement, the intake of a fan-out and the adapters are internal to the controller; the test
// project holds them directly, on ledgers and rows of its own.
[assembly: InternalsVisibleTo("OutWit.Controller.AI.Vision.Tests")]
