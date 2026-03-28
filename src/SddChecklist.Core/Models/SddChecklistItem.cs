namespace SddChecklist.Core.Models;

/// <summary>
/// A single requirement entry in the SDD checklist.
/// Each item has a stable ID (e.g. "M1.1.1") that the AI uses to reference it.
/// </summary>
public class SddChecklistItem
{
    /// <summary>Stable identifier, e.g. "M1.1.1". Format: M&lt;module&gt;.&lt;subsection&gt;.&lt;index&gt;.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Human-readable requirement text parsed from the checklist Markdown.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// True when this requirement has been identified as implemented.
    /// Set by the AI analysis pipeline (AnalyzeAsync) or the planning session
    /// (GenerateSddFromPlanningSession). After bulk mutation call
    /// <see cref="SddModule.InvalidateCountCache"/>.
    /// </summary>
    public bool IsChecked { get; set; }

    /// <summary>Optional: file/line reference or other evidence that the requirement is met.</summary>
    public string? Evidence { get; set; }

    /// <summary>Optional: reviewer notes or additional context for this item.</summary>
    public string? Notes { get; set; }
}
