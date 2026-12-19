# OutWit.Controller.Variables

A core OmnibusCloud controller that provides basic variable types and operations for the distributed computing system.

## Overview

This controller is a fundamental building block for OmnibusCloud. It provides all primitive variable types, collections, and basic operations needed to work with data in OmnibusCloud jobs.

## Dependencies

None. This is a base controller that other controllers depend on.

## Variable Types

The controller provides the following variable types:

### Primitive Types

| Type | Script Name | Description |
|------|-------------|-------------|
| Boolean | `Bool` | True/false values |
| Byte | `Byte` | 8-bit unsigned integer (0-255) |
| SByte | `SByte` | 8-bit signed integer (-128 to 127) |
| Short | `Short` | 16-bit signed integer |
| UShort | `UShort` | 16-bit unsigned integer |
| Integer | `Int` | 32-bit signed integer |
| UInteger | `UInt` | 32-bit unsigned integer |
| Long | `Long` | 64-bit signed integer |
| ULong | `ULong` | 64-bit unsigned integer |
| Float | `Float` | Single-precision floating point |
| Double | `Double` | Double-precision floating point |
| Decimal | `Decimal` | High-precision decimal |
| String | `String` | Text string |

### Complex Types

| Type | Script Name | Description |
|------|-------------|-------------|
| DateTime | `DateTime` | Date and time value |
| DateTimeOffset | `DateTimeOffset` | Date/time with timezone |
| TimeSpan | `TimeSpan` | Duration/interval |
| Guid | `Guid` | Globally unique identifier |
| Color | `Color` | RGBA color value (8-bit channels, serialised as `#AARRGGBB`) |
| Blob | `Blob` | Reference to a binary blob managed by `IWitBlobService` (used by Render/Matrices for large payloads) |
| Object | `Object` | Generic object container — any MemoryPack-serialisable payload |
| Tuple | `Tuple` | Key-value pair |
| Array | `Array` | Generic array |
| ProcessingOptions | `ProcessingOptions` | Distributed processing configuration (used by Grid.ForEach + others) |

### Collections

Every primitive and complex type above (except `Array`, `ProcessingOptions`) has a matching `<Type>Collection` — `IntCollection`, `StringCollection`, `BlobCollection`, `ObjectCollection`, `TupleCollection`, etc.

## Activities

### Value Assignment

Each variable type has an assignment activity with the same name, except `Blob` and `BlobCollection`: a blob comes as a
job parameter or from an activity.

```
Int:count = 42;
String:name = "Hello";
Bool:flag = true;
Double:value = 3.14;
```

### Range Generation

Generate sequences of numbers:

```
IntCollection:numbers = Int.Range(0, 100);
DoubleCollection:values = Double.Range(0.0, 1.0, 0.1);
```

`Type.Range(from, to)` or `Type.Range(from, to, step)`, for every numeric type. `from` is in the range and `to` is not, so the
second line gives ten values, 0 to 0.9. Without a step it is 1. A range that ends where it starts is empty; one that
would fall, a step that is not above zero, and a range of more than 100,000,000 values are errors. The values are
computed from their place and do not gather rounding.

### Utility Activities

| Activity | Description | Example |
|----------|-------------|---------|
| `DateTime.Now()` | Current date/time, in UTC | `DateTime:now = DateTime.Now();` |
| `DateTimeOffset.Now()` | Current date/time, in UTC | `DateTimeOffset:now = DateTimeOffset.Now();` |
| `NewGuid()` | Generate new GUID | `Guid:id = NewGuid();` |

## Usage Examples

### Basic Variable Declaration

```
Job:Example()
{
    Int:counter = 0;
    String:message = "Processing started";
    Double:threshold = 0.95;
    Bool:isComplete = false;
}
```

### Working with Collections

```
Job:CollectionExample()
{
    IntCollection:numbers = Int.Range(1, 10);
    StringCollection:names = StringCollection(["Alice", "Bob", "Charlie"]);

    Guid:first = NewGuid();
    GuidCollection:ids = [first, "00112233-4455-6677-8899-aabbccddeeff"];
}
```

### Processing Options for Distributed Execution

```
Job:DistributedExample()
{
    ~ "Balanced" or "Queued"; a second number limits how many nodes take part ~
    ProcessingOptions:opts = ProcessingOptions("Balanced", 4);

    ~ Use opts with Grid.ForEach for distributed processing ~
}
```

## Changes

### 1.0.5

An existing script may get other values, or fail where it went on, than with 1.0.4:

- `Double.Range` and `Float.Range` compute each value from its place. `Double.Range(0, 1, 0.1)` has ten values; it had
  eleven, the last one 0.9999999999999999. The other values may differ in their last digits.
- A step that was given and cannot be read is an error: 0.5 for whole numbers, a variable of another type, a misspelt name.
  It counted as 1.
- The same holds for the time of `DateTime` and `DateTimeOffset` (it became midnight), the offset (it became zero), the days
  and milliseconds of `TimeSpan` (they were left out) and the alpha of `Color` (it became 255).
- A range that ends where it starts is empty. It failed, so a script over no items failed.
- A range whose last step passes the end of its type ends: `Byte.Range(0, 255, 2)` never did and filled the memory. A range
  of more than 100,000,000 values is refused.
- `GuidCollection`, `ColorCollection`, `DateTimeCollection`, `DateTimeOffsetCollection` and `TimeSpanCollection` take
  variables in their list. They failed.

## Project Structure

```
OutWit.Controller.Variables/
  Variables/           - Variable type wrappers (WitVariableInteger, WitVariableColor, ...)
  Collections/         - Collection wrappers (WitVariableIntegerCollection, ...)
  Activities/          - Activity DTOs (WitActivityInteger, WitActivityIntegerRange, ...)
  Adapters/            - Activity adapters — parse params + run the work
  Interfaces/          - Internal marker interfaces shared across this controller's adapters
  Utils/               - Ranges (how a range is counted), exception-message helpers (ExceptionsUtils)
  Properties/          - Localized error strings (Resources.resx)
  build/               - Consumer-side MSBuild .targets shipped inside the nupkg
  WitControllerVariablesModule.cs - Plugin entry point (DI registrations)

OutWit.Controller.Variables.Model/
  WitColor.cs          - Shared RGBA value type
  Utils/               - VariablesUtils (hex parsing helpers)
```

## Creating Custom Variable Types

To create a custom variable type:

1. Create a class inheriting from `WitVariable<T>`
2. Add the `[Variable("TypeName")]` attribute
3. Implement serialization with `[MemoryPackable]`
4. Register in the module with `services.AddVariable<YourVariable>()`

See existing variable implementations for reference.
