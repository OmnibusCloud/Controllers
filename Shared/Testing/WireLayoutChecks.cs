using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace OutWit.Controller.Testing;

/// <summary>
/// Holds a controller's names and wire layout to the baseline committed beside its tests.
/// </summary>
internal static class WireLayoutChecks
{
    #region Constants

    /// <summary>Set to a folder to have the current layouts written there, to move a baseline on purpose.</summary>
    private const string WRITE_VARIABLE = "OUTWIT_WRITE_WIRE_BASELINE";

    #endregion

    #region Functions

    /// <summary>The names scripts use are the baseline's, each with its type.</summary>
    /// <param name="layout">The layout of the controller.</param>
    /// <param name="baseline">The baseline file.</param>
    public static void NamesAreTheBaselines(WireLayout layout, string baseline)
    {
        WriteWhenAsked(layout, baseline);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(baseline));

        var expected = document.RootElement.GetProperty("names").EnumerateObject().Select(name => $"{name.Name} = {name.Value.GetString()}");

        Assert.That(layout.Names().Select(name => $"{name.Key} = {name.Value}"), Is.EqualTo(expected),
            "a name a script uses was added, removed or given to another type. Scripts live outside this repository: only add.");
    }

    /// <summary>Every type that travels has the baseline's members and makes the baseline's bytes.</summary>
    /// <param name="layout">The layout of the controller.</param>
    /// <param name="baseline">The baseline file.</param>
    public static void LayoutIsTheBaselines(WireLayout layout, string baseline)
    {
        WriteWhenAsked(layout, baseline);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(baseline));

        var expected = document.RootElement.GetProperty("types").EnumerateObject().ToDictionary(type => type.Name, type => type.Value);
        var actual = layout.Types().ToDictionary(WireLayout.NameOf);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys), "a type that travels was added or removed: the baseline lists every one");

            foreach (var (name, type) in actual)
            {
                if (!expected.TryGetValue(name, out JsonElement pinned))
                    continue;

                Assert.That(WireLayout.Members(type), Is.EqualTo(pinned.GetProperty("members").EnumerateArray().Select(member => member.GetString())),
                    $"{name}: a member was moved, renamed, retyped, added or removed. Only append, at the end.");
                Assert.That(layout.Bytes(type), Is.EqualTo(pinned.GetProperty("bytes").GetString()),
                    $"{name}: the same value makes other bytes than the published layout: a deployed node would misread it.");
            }
        });
    }

    /// <summary>The bytes of the baseline are read back as the samples they were made of.</summary>
    /// <param name="layout">The layout of the controller.</param>
    /// <param name="baseline">The baseline file.</param>
    public static void TheBaselinesBytesAreRead(WireLayout layout, string baseline)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(baseline));

        var types = layout.Types().ToDictionary(WireLayout.NameOf);

        Assert.Multiple(() =>
        {
            foreach (JsonProperty type in document.RootElement.GetProperty("types").EnumerateObject())
            {
                object? read = WireLayout.Read(type.Value.GetProperty("bytes").GetString()!);

                Assert.That(read, Is.InstanceOf(types[type.Name]), type.Name);
                Assert.That(OutWit.Common.Values.ValueUtils.Check(read, layout.Sample(types[type.Name])), Is.True, $"{type.Name}: what was read is not what was written");
            }
        });
    }

    private static void WriteWhenAsked(WireLayout layout, string baseline)
    {
        if (Environment.GetEnvironmentVariable(WRITE_VARIABLE) is not { Length: > 0 } folder)
            return;

        // Named after the test project, as the baseline in its folder is.
        string project = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(baseline)))!;

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{project}.json"), layout.Describe());
    }

    #endregion
}
