namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The words <see cref="VisionManifestReader"/> refuses a manifest with, each naming the first rule of
/// <c>vision-manifest/1</c> it breaks. A preflight refuses such a manifest with
/// <see cref="VisionPreflightWords.MANIFEST_INVALID"/> and this word beside it.
/// </summary>
public static class VisionManifestWords
{
    #region Constants

    /// <summary>The manifest is larger than 1 MiB.</summary>
    public const string TOO_LARGE = "too_large";

    /// <summary>Not one JSON object in UTF-8.</summary>
    public const string NOT_JSON = "not_json";

    /// <summary>A key the format does not have, a key twice, or a required key missing (<c>schema</c>, <c>name</c>, <c>categories</c>, <c>instances</c>).</summary>
    public const string KEYS = "keys";

    /// <summary><c>schema</c> is not <c>vision-manifest/1</c>.</summary>
    public const string SCHEMA = "schema";

    /// <summary><c>name</c> is not a text of 1..64 characters.</summary>
    public const string NAME = "name";

    /// <summary><c>categories</c> is not a list of 1..1,000 objects of <c>id</c>, <c>name</c> and an optional <c>supercategory</c>.</summary>
    public const string CATEGORIES = "categories";

    /// <summary>A category's <c>id</c> is not an integer in 1..65,535, or comes twice.</summary>
    public const string CATEGORY_ID = "category_id";

    /// <summary>A category's <c>name</c> is not a text of 1..64 characters, or comes twice; or its <c>supercategory</c> is not a text of at most 64.</summary>
    public const string CATEGORY_NAME = "category_name";

    /// <summary><c>instances</c> is not a list of 1..32,767 objects of <c>pass_index</c> and <c>category_id</c>.</summary>
    public const string INSTANCES = "instances";

    /// <summary>An instance's <c>pass_index</c> is not an integer in 1..32,767, or comes twice.</summary>
    public const string PASS_INDEX = "pass_index";

    /// <summary>An instance's <c>category_id</c> is not one of the categories.</summary>
    public const string CATEGORY_UNKNOWN = "category_unknown";

    /// <summary><c>parameters</c> is not a list of objects of <c>name</c> and <c>range</c>, or its texts are over 4 KB together.</summary>
    public const string PARAMETERS = "parameters";

    /// <summary><c>licence</c> is not a text of at most 4 KB.</summary>
    public const string LICENCE = "licence";

    /// <summary><c>description</c> is not a text of at most 4 KB.</summary>
    public const string DESCRIPTION = "description";

    /// <summary>Every word, in the order the reader checks them.</summary>
    public static readonly IReadOnlyList<string> ALL =
    [
        TOO_LARGE, NOT_JSON, KEYS, SCHEMA, NAME, CATEGORIES, CATEGORY_ID, CATEGORY_NAME, INSTANCES, PASS_INDEX, CATEGORY_UNKNOWN, PARAMETERS, LICENCE,
        DESCRIPTION
    ];

    #endregion
}
