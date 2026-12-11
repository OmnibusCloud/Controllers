namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// Writes a manifest (<c>vision-manifest/1</c>) as <see cref="VisionManifestReader"/> reads it back: the
/// keys in the format's order, a supercategory only when there is one, the optional texts only when
/// they are not empty. For an application or a template kit that makes a manifest from a class map.
/// </summary>
public static class VisionManifestWriter
{
    #region Functions

    /// <summary>
    /// Writes a manifest.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>Its bytes: compact UTF-8 JSON.</returns>
    public static byte[] Write(VisionManifestData manifest)
    {
        return VisionDocumentWriter.Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.MANIFEST);
            json.WriteString("name", manifest.Name);
            json.WriteStartArray("categories");
            foreach (var category in manifest.Categories)
            {
                json.WriteStartObject();
                json.WriteNumber("id", category.Id);
                json.WriteString("name", category.Name);
                if (category.Supercategory.Length > 0)
                    json.WriteString("supercategory", category.Supercategory);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("instances");
            foreach (var instance in manifest.Instances)
            {
                json.WriteStartObject();
                json.WriteNumber("pass_index", instance.PassIndex);
                json.WriteNumber("category_id", instance.CategoryId);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            if (manifest.Parameters.Count > 0)
            {
                json.WriteStartArray("parameters");
                foreach (var parameter in manifest.Parameters)
                {
                    json.WriteStartObject();
                    json.WriteString("name", parameter.Name);
                    json.WriteString("range", parameter.Range);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
            }

            if (manifest.Licence.Length > 0)
                json.WriteString("licence", manifest.Licence);
            if (manifest.Description.Length > 0)
                json.WriteString("description", manifest.Description);
        });
    }

    #endregion
}
