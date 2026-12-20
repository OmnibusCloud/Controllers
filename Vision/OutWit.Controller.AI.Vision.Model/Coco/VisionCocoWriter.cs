using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Coco;

/// <summary>
/// Writes the COCO file of one shard (<c>shard-NNNNN.json</c>): standard COCO <c>instances</c> over
/// the shard's own images. <c>info</c> carries the manifest's description, version <c>"1"</c>, the
/// controller and the day the dataset was assembled, from the server; <c>licenses</c> one entry, the manifest's
/// licence; <c>images</c> one a frame (its id the frame number, its file the archive's entry);
/// <c>annotations</c> one an object (its id frame × 65,536 + <c>pass_index</c>, unique and reproducible;
/// its class from the manifest's instances; <c>bbox</c> integer <c>[x, y, w, h]</c> of the visible
/// pixels; <c>area</c> the pixel count; <c>segmentation</c> the compressed RLE as the row has it,
/// column-major, with <c>size</c> <c>[h, w]</c>; <c>iscrowd</c> 0; and an extra <c>pass_index</c>);
/// <c>categories</c> the manifest's. pycocotools loads it and decodes every mask as it is.
/// </summary>
public static class VisionCocoWriter
{
    #region Constants

    /// <summary>The one licence's id, which every image names.</summary>
    public const int LICENCE_ID = 1;

    /// <summary>The factor of a frame in an annotation's id: room for every <c>pass_index</c>.</summary>
    public const long ID_FACTOR = 65_536;

    /// <summary>What COCO's <c>info.contributor</c> names: the controller.</summary>
    public const string CONTRIBUTOR = "OutWit.Controller.AI.Vision";

    #endregion

    #region Functions

    /// <summary>
    /// Writes a shard's COCO file.
    /// </summary>
    /// <param name="output">Where.</param>
    /// <param name="manifest">The manifest: the classes and the class map.</param>
    /// <param name="rows">The shard's frames: its <c>ok</c> rows that are in the dataset, in frame order.</param>
    /// <param name="controllerVersion">The controller's version.</param>
    /// <param name="completed">The day the dataset was assembled, from the server.</param>
    /// <exception cref="VisionDocumentException">A row is not <c>ok</c>, out of frame order, of another size, or names a <c>pass_index</c> the manifest does not map.</exception>
    public static void Write(Stream output, VisionManifestData manifest, IReadOnlyList<VisionAnnotationRow> rows, string controllerVersion, DateOnly completed)
    {
        var categories = manifest.CategoryMap();
        Check(categories, rows);

        using var json = new Utf8JsonWriter(output, VisionDocumentWriter.JSON);
        json.WriteStartObject();

        json.WriteStartObject("info");
        json.WriteString("description", manifest.Description);
        json.WriteString("url", "");
        json.WriteString("version", VisionDocumentWords.COCO_VERSION);
        json.WriteNumber("year", completed.Year);
        json.WriteString("contributor", $"{CONTRIBUTOR} {controllerVersion}");
        json.WriteString("date_created", completed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        json.WriteEndObject();

        json.WriteStartArray("licenses");
        json.WriteStartObject();
        json.WriteNumber("id", LICENCE_ID);
        json.WriteString("name", manifest.Licence);
        json.WriteString("url", "");
        json.WriteEndObject();
        json.WriteEndArray();

        json.WriteStartArray("images");
        foreach (var row in rows)
        {
            json.WriteStartObject();
            json.WriteNumber("id", row.Frame);
            json.WriteString("file_name", VisionImageArchiveChecker.EntryName(row.Frame));
            json.WriteNumber("width", row.Width);
            json.WriteNumber("height", row.Height);
            json.WriteNumber("license", LICENCE_ID);
            json.WriteEndObject();
        }

        json.WriteEndArray();

        json.WriteStartArray("annotations");
        foreach (var row in rows)
        {
            foreach (var item in row.Objects)
            {
                json.WriteStartObject();
                json.WriteNumber("id", row.Frame * ID_FACTOR + item.PassIndex);
                json.WriteNumber("image_id", row.Frame);
                json.WriteNumber("category_id", categories[item.PassIndex]);
                json.WriteStartObject("segmentation");
                json.WriteStartArray("size");
                json.WriteNumberValue(row.Height);
                json.WriteNumberValue(row.Width);
                json.WriteEndArray();
                json.WriteString("counts", item.Rle);
                json.WriteEndObject();
                json.WriteNumber("area", item.Pixels);
                json.WriteStartArray("bbox");
                foreach (var value in item.Box)
                    json.WriteNumberValue(value);
                json.WriteEndArray();
                json.WriteNumber("iscrowd", 0);
                json.WriteNumber("pass_index", item.PassIndex);
                json.WriteEndObject();
            }
        }

        json.WriteEndArray();

        json.WriteStartArray("categories");
        foreach (var category in manifest.Categories)
        {
            json.WriteStartObject();
            json.WriteNumber("id", category.Id);
            json.WriteString("name", category.Name);
            json.WriteString("supercategory", category.Supercategory);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    /// <summary>
    /// Writes a shard's COCO file into memory.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="rows">The shard's frames.</param>
    /// <param name="controllerVersion">The controller's version.</param>
    /// <param name="completed">The day the dataset was assembled, from the server.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Write(VisionManifestData manifest, IReadOnlyList<VisionAnnotationRow> rows, string controllerVersion, DateOnly completed)
    {
        using var buffer = new MemoryStream();
        Write(buffer, manifest, rows, controllerVersion, completed);
        return buffer.ToArray();
    }

    #endregion

    #region Tools

    private static void Check(IReadOnlyDictionary<int, int> categories, IReadOnlyList<VisionAnnotationRow> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Status != RenderAnnotationStatus.OK)
                throw new VisionDocumentException($"frame {row.Frame} is not ok");
            if (i > 0 && (row.Frame <= rows[i - 1].Frame || row.Width != rows[0].Width || row.Height != rows[0].Height))
                throw new VisionDocumentException($"frame {row.Frame} is out of frame order or of another size");

            foreach (var item in row.Objects)
            {
                if (!categories.ContainsKey(item.PassIndex))
                    throw new VisionDocumentException($"pass_index {item.PassIndex} of frame {row.Frame} is not in the manifest");
            }
        }
    }

    #endregion
}
