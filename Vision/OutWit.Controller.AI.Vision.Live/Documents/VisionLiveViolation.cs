namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>One thing the documents of a run do not hold to: the rule's word and what was found.</summary>
/// <param name="Rule">The rule's word (<c>report_by_status</c>, <c>coco_area</c>, <c>archive_sha256</c>, ...).</param>
/// <param name="Detail">What was found, with its place; never a value of a machine.</param>
internal sealed record VisionLiveViolation(string Rule, string Detail);
