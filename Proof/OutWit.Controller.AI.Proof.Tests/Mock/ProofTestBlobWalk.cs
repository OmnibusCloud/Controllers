using System.Collections;
using System.Reflection;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The blobs a value names, as a server finds them: every id that is the value, stands in a list, or is a
/// property of an object, down to a depth. The server keeps for the job what it finds so in the parameters
/// and in what a machine returned, and carries it to and from the machines of another server; it opens no
/// blob to look for more.
/// </summary>
internal static class ProofTestBlobWalk
{
    #region Constants

    /// <summary>How deep a server looks.</summary>
    private const int MAX_DEPTH = 6;

    #endregion

    #region Functions

    /// <summary>The blobs a value names.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Their ids, each once.</returns>
    public static IReadOnlyCollection<Guid> Find(object? value)
    {
        var found = new HashSet<Guid>();
        Find(value, 0, found);
        return found;
    }

    private static void Find(object? value, int depth, HashSet<Guid> found)
    {
        if (value == null || depth > MAX_DEPTH)
            return;

        if (value is Guid blobId)
        {
            if (blobId != Guid.Empty)
                found.Add(blobId);

            return;
        }

        var type = value.GetType();
        if (value is string || type.IsPrimitive || type.IsEnum)
            return;

        if (value is IEnumerable collection)
        {
            foreach (var item in collection)
                Find(item, depth + 1, found);

            return;
        }

        if (type.IsValueType && type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
            return;

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length == 0))
            Find(property.GetValue(value), depth + 1, found);
    }

    #endregion
}
