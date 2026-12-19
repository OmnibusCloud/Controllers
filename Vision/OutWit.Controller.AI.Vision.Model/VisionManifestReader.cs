using System.Text;
using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// Reads a template's manifest (<c>vision-manifest/1</c>) and holds it to the format: one JSON object
/// of the keys <c>schema</c>, <c>name</c>, <c>categories</c>, <c>instances</c> and the optional
/// <c>parameters</c>, <c>licence</c> and <c>description</c>, each once; 1..1,000 categories with unique
/// ids in 1..65,535 and unique names of 1..64 characters; every <c>pass_index</c> that may appear,
/// unique, in 1..32,767, with a category of the manifest; the texts the dataset carries at most 4 KB
/// each. A manifest that breaks a rule is refused with the word of the first rule it breaks
/// (<see cref="VisionManifestWords"/>). Whether the template uses every entry and labels nothing the
/// manifest does not map is the preflight's question (it needs the template's inventory).
/// </summary>
public static class VisionManifestReader
{
    #region Constants

    /// <summary>The largest manifest: 1 MiB.</summary>
    public const int MAX_BYTES = 1024 * 1024;

    /// <summary>The most categories.</summary>
    public const int MAX_CATEGORIES = 1000;

    /// <summary>The largest category id.</summary>
    public const int MAX_CATEGORY_ID = 65535;

    /// <summary>The longest name of the dataset, a category or a supercategory, in characters.</summary>
    public const int MAX_NAME_CHARACTERS = 64;

    /// <summary>The largest <c>pass_index</c>.</summary>
    public const int MAX_PASS_INDEX = 32767;

    /// <summary>The most bytes (UTF-8) of the licence, of the description, and of the parameters' texts together.</summary>
    public const int MAX_TEXT_BYTES = 4096;

    private static readonly string[] KEYS = ["schema", "name", "categories", "instances", "parameters", "licence", "description"];

    private static readonly string[] REQUIRED = ["schema", "name", "categories", "instances"];

    private static readonly JsonDocumentOptions JSON = new() { MaxDepth = 8 };

    #endregion

    #region Functions

    /// <summary>
    /// Reads a manifest.
    /// </summary>
    /// <param name="manifest">The manifest's bytes (UTF-8 JSON).</param>
    /// <returns>The manifest, or the word of the first rule it breaks.</returns>
    public static VisionManifestReading Read(ReadOnlySpan<byte> manifest)
    {
        if (manifest.Length > MAX_BYTES)
            return Refused(VisionManifestWords.TOO_LARGE);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(manifest.ToArray(), JSON);
        }
        catch (JsonException)
        {
            return Refused(VisionManifestWords.NOT_JSON);
        }

        using (document)
        {
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object ? Parse(root) : Refused(VisionManifestWords.NOT_JSON);
        }
    }

    #endregion

    #region Tools

    private static VisionManifestReading Parse(JsonElement root)
    {
        var names = root.EnumerateObject().Select(property => property.Name).ToList();
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Count || names.Any(name => !KEYS.Contains(name))
            || REQUIRED.Any(name => !names.Contains(name)))
            return Refused(VisionManifestWords.KEYS);

        if (root.GetProperty("schema").ValueKind != JsonValueKind.String || root.GetProperty("schema").GetString() != VisionDocumentWords.MANIFEST)
            return Refused(VisionManifestWords.SCHEMA);

        if (!TryName(root.GetProperty("name"), out var name))
            return Refused(VisionManifestWords.NAME);

        var word = ReadCategories(root.GetProperty("categories"), out var categories);
        if (word != null)
            return Refused(word);

        word = ReadInstances(root.GetProperty("instances"), categories, out var instances);
        if (word != null)
            return Refused(word);

        var parameters = new List<VisionParameterData>();
        if (root.TryGetProperty("parameters", out var listed) && !TryParameters(listed, parameters))
            return Refused(VisionManifestWords.PARAMETERS);

        if (!TryText(root, "licence", out var licence))
            return Refused(VisionManifestWords.LICENCE);

        if (!TryText(root, "description", out var description))
            return Refused(VisionManifestWords.DESCRIPTION);

        return new VisionManifestReading(new VisionManifestData
        {
            Name = name,
            Categories = categories,
            Instances = instances,
            Parameters = parameters,
            Licence = licence,
            Description = description
        }, null);
    }

    private static string? ReadCategories(JsonElement element, out List<VisionCategoryData> categories)
    {
        categories = [];
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() is 0 or > MAX_CATEGORIES)
            return VisionManifestWords.CATEGORIES;

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !HasKeys(item, ["id", "name"], ["supercategory"]))
                return VisionManifestWords.CATEGORIES;

            var id = item.GetProperty("id");
            if (id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var value) || value is < 1 or > MAX_CATEGORY_ID
                || categories.Any(category => category.Id == value))
                return VisionManifestWords.CATEGORY_ID;

            if (!TryName(item.GetProperty("name"), out var name) || categories.Any(category => category.Name == name))
                return VisionManifestWords.CATEGORY_NAME;

            var supercategory = "";
            if (item.TryGetProperty("supercategory", out var super)
                && (super.ValueKind != JsonValueKind.String || Characters(supercategory = super.GetString()!) > MAX_NAME_CHARACTERS))
                return VisionManifestWords.CATEGORY_NAME;

            categories.Add(new VisionCategoryData { Id = value, Name = name, Supercategory = supercategory });
        }

        return null;
    }

    private static string? ReadInstances(JsonElement element, List<VisionCategoryData> categories, out List<VisionInstanceData> instances)
    {
        instances = [];
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() is 0 or > MAX_PASS_INDEX)
            return VisionManifestWords.INSTANCES;

        var seen = new HashSet<int>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !HasKeys(item, ["pass_index", "category_id"], []))
                return VisionManifestWords.INSTANCES;

            var passIndex = item.GetProperty("pass_index");
            if (passIndex.ValueKind != JsonValueKind.Number || !passIndex.TryGetInt32(out var value) || value is < 1 or > MAX_PASS_INDEX || !seen.Add(value))
                return VisionManifestWords.PASS_INDEX;

            var categoryId = item.GetProperty("category_id");
            if (categoryId.ValueKind != JsonValueKind.Number || !categoryId.TryGetInt32(out var category) || categories.All(known => known.Id != category))
                return VisionManifestWords.CATEGORY_UNKNOWN;

            instances.Add(new VisionInstanceData { PassIndex = value, CategoryId = category });
        }

        return null;
    }

    private static bool TryParameters(JsonElement element, List<VisionParameterData> parameters)
    {
        if (element.ValueKind != JsonValueKind.Array)
            return false;

        var bytes = 0;
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !HasKeys(item, ["name", "range"], [])
                || item.GetProperty("name").ValueKind != JsonValueKind.String || item.GetProperty("range").ValueKind != JsonValueKind.String)
                return false;

            var parameter = new VisionParameterData { Name = item.GetProperty("name").GetString()!, Range = item.GetProperty("range").GetString()! };
            bytes += Encoding.UTF8.GetByteCount(parameter.Name) + Encoding.UTF8.GetByteCount(parameter.Range);
            if (bytes > MAX_TEXT_BYTES)
                return false;

            parameters.Add(parameter);
        }

        return true;
    }

    /// <summary>
    /// An optional text of the manifest: empty when it is not there, refused when it is not a text of at most 4 KB.
    /// </summary>
    private static bool TryText(JsonElement root, string key, out string text)
    {
        text = "";
        if (!root.TryGetProperty(key, out var element))
            return true;
        if (element.ValueKind != JsonValueKind.String)
            return false;

        text = element.GetString()!;
        return Encoding.UTF8.GetByteCount(text) <= MAX_TEXT_BYTES;
    }

    private static bool TryName(JsonElement element, out string name)
    {
        name = element.ValueKind == JsonValueKind.String ? element.GetString()! : "";
        return element.ValueKind == JsonValueKind.String && Characters(name) is >= 1 and <= MAX_NAME_CHARACTERS;
    }

    /// <summary>
    /// Whether an object has every required key, any of the optional ones, and nothing else, each once.
    /// </summary>
    private static bool HasKeys(JsonElement element, string[] required, string[] optional)
    {
        var names = element.EnumerateObject().Select(property => property.Name).ToList();
        return names.Distinct(StringComparer.Ordinal).Count() == names.Count
               && required.All(names.Contains)
               && names.All(name => required.Contains(name) || optional.Contains(name));
    }

    /// <summary>
    /// A text's length in characters (Unicode scalar values), as a schema's <c>maxLength</c> counts them.
    /// </summary>
    private static int Characters(string text)
    {
        return text.EnumerateRunes().Count();
    }

    private static VisionManifestReading Refused(string word)
    {
        return new VisionManifestReading(null, word);
    }

    #endregion
}
