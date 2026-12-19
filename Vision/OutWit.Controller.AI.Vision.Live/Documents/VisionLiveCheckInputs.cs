using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>What the check of a folder is given besides the folder.</summary>
/// <param name="Manifest">The manifest the run was given, read; null when it is not known.</param>
/// <param name="ManifestSha256">Its SHA-256; null when it is not known.</param>
/// <param name="TemplateSha256">The SHA-256 of the template the run was given; null when it is not known.</param>
/// <param name="Python">A Python with pycocotools; null when the step is not run.</param>
/// <param name="Sample">How many shards' images are checked whole.</param>
internal sealed record VisionLiveCheckInputs(VisionManifestData? Manifest, string? ManifestSha256, string? TemplateSha256, string? Python, int Sample);
