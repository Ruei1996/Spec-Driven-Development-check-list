// SddDocument — top-level container for a complete SDD checklist with metadata.
//
// Architecture: Aggregate root for SDD specification documents
// Responsibilities:
//   - Holds project metadata (name, description, version, generation timestamp)
//   - Aggregates all modules with their subsections and checklist items
//   - Provides computed properties for coverage metrics (TotalItems, CheckedItems, CompletionPercentage)
//
// Usage:
//   var doc = parser.ParseFromEmbeddedResource();
//   var coverage = doc.CompletionPercentage;  // e.g., 45.2%
//   var checked = doc.CheckedItems;           // e.g., 120 items
//
// Performance notes:
//   - CompletionPercentage captures TotalItems in a local to avoid calling the property twice
//   - TotalItems and CheckedItems iterate all modules/items, so avoid calling them in tight loops

namespace SddChecklist.Core.Models;

/// <summary>
/// Top-level SDD document container holding project metadata and all module content.
/// Produced by SddMarkdownParser and annotated by ProjectAnalyzerService.
/// </summary>
public class SddDocument
{
    /// <summary>Project name (user-assigned during planning or inferred from scan path).</summary>
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>Project description or purpose statement.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>SDD document version (semantic version string, e.g. "1.0.0").</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>UTC timestamp when this document was generated.</summary>
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Human-readable string identifying the tool/service that generated this document.</summary>
    public string GeneratedBy { get; set; } = "SDD Checklist Tool";

    /// <summary>All SDD modules (e.g., M1 through M18 for the full SDD specification).</summary>
    public List<SddModule> Modules { get; set; } = new();

    /// <summary>
    /// Sum of TotalItems across all modules. O(M) after SddModule caching.
    /// Cache invalidation happens when individual modules recompute their cached item counts.
    /// </summary>
    public int TotalItems => Modules.Sum(m => m.TotalItems);

    /// <summary>
    /// Sum of CheckedItems across all modules. O(M) after SddModule caching.
    /// Reflects the current IsChecked state of all items across all modules.
    /// </summary>
    public int CheckedItems => Modules.Sum(m => m.CheckedItems);

    /// <summary>
    /// Percentage of checked items (0–100, rounded to 1 decimal place).
    /// Captures TotalItems in a local to avoid calling the property twice,
    /// improving performance when total is zero (short-circuit evaluation).
    ///
    /// Returns 0 when TotalItems is zero (empty SDD).
    /// </summary>
    public double CompletionPercentage
    {
        get
        {
            var total = TotalItems;
            return total > 0 ? Math.Round((double)CheckedItems / total * 100, 1) : 0;
        }
    }
}
