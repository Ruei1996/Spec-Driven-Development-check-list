// SddChecklistItem — represents a single requirement in the SDD specification.
//
// Architecture: Leaf node in the SDD specification tree
// Responsibilities:
//   - Holds requirement metadata (ID, description, checked state)
//   - Optionally stores evidence and reviewer notes
//   - Immutable except for IsChecked and Notes (which may be updated by analysis or review)
//
// Usage:
//   item.IsChecked = true;  // Mark requirement as implemented
//   item.Evidence = "src/auth/LoginController.cs:42";  // Optional: where it was found
//   item.Notes = "Verified against tests";  // Optional: reviewer comments
//
// Notes:
//   - The ID follows a stable format (M<module>.<subsection>.<index>) that persists
//     across SDD template versions, allowing AI analysis to reliably reference items
//   - Evidence and Notes are optional; they are omitted from generated documents if empty

namespace SddChecklist.Core.Models;

/// <summary>
/// A single requirement entry in the SDD checklist.
/// Each item has a stable ID (e.g. "M1.1.1") that the AI uses to reference it.
/// </summary>
public class SddChecklistItem
{
    /// <summary>
    /// Stable identifier, e.g. "M1.1.1".
    /// Format: M&lt;module&gt;.&lt;subsection&gt;.&lt;index&gt;.
    /// This format is preserved across SDD template versions so AI analysis
    /// and reports can reliably reference items without breakage.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable requirement text parsed from the checklist Markdown.
    /// Example: "Implement update operation with validation"
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// True when this requirement has been identified as implemented.
    /// Set by the AI analysis pipeline (AnalyzeAsync) or the planning session
    /// (GenerateSddFromPlanningSession). After bulk mutation call
    /// <see cref="SddModule.InvalidateCountCache"/> to refresh module-level counts.
    ///
    /// Default: false (requirement not yet verified as implemented).
    /// </summary>
    public bool IsChecked { get; set; }

    /// <summary>
    /// Optional: file path, line number, or other evidence that the requirement is met.
    /// Example: "src/OrderService.cs:145" or "OrderService.Update method"
    /// Omitted from generated documents if null or empty.
    /// </summary>
    public string? Evidence { get; set; }

    /// <summary>
    /// Optional: reviewer notes or additional context for this item.
    /// Example: "Verified against integration tests" or "Pending security review"
    /// Stored as blockquote in generated Markdown if present.
    /// </summary>
    public string? Notes { get; set; }
}
