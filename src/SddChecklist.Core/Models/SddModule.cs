// SddModule and SddSubsection — hierarchical containers for SDD requirements.
//
// Architecture: Composite pattern for nested checklist structure
// Hierarchy: SddModule → SddSubsection → SddChecklistItem
//
// Caching strategy:
//   - TotalItems and CheckedItems use nullable fields (_totalItems, _checkedItems)
//   - Computed on first access via ??= operator (null-coalescing assignment)
//   - Must be invalidated via InvalidateCountCache() after bulk IsChecked mutations
//   - Without caching, O(M*n) cost when accessed in loops across 18 modules
//
// Usage:
//   var module = doc.Modules[0];
//   var total = module.TotalItems;  // Cached after first access
//   // ... mutate IsChecked flags ...
//   module.InvalidateCountCache();  // Reset cache before re-reading counts
//   var checked = module.CheckedItems;  // Recomputed with new values

namespace SddChecklist.Core.Models;

/// <summary>
/// A subsection within an SDD module, grouping related requirements.
/// Example: "M1.1 Create Operations" under Module 1.
/// </summary>
public class SddSubsection
{
    /// <summary>Subsection number, typically in decimal notation (e.g., "1.1", "1.2").</summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>Subsection display name describing the functional area.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>All checklist items in this subsection.</summary>
    public List<SddChecklistItem> Items { get; set; } = new();
}

/// <summary>
/// A top-level SDD module (e.g., M1 "CRUD Operations", M2 "Authentication").
/// Modules contain subsections, which contain individual checklist items.
/// </summary>
public class SddModule
{
    /// <summary>Module identifier in Chinese numerals (e.g., "一" for M1, "二" for M2).</summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>Module display name describing the functional area.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>All subsections in this module.</summary>
    public List<SddSubsection> Subsections { get; set; } = new();

    // Lazy cache fields — populated on first access, invalidated when IsChecked flags change.
    // Without caching, TotalItems and CheckedItems each call SelectMany on every access,
    // which compounds to O(M*n) when accessed in loops across 18 modules.
    private int? _totalItems;
    private int? _checkedItems;

    /// <summary>
    /// Returns all checklist items across all subsections as a deferred enumerable.
    /// Useful for iteration and filtering, but does not trigger caching.
    /// </summary>
    public IEnumerable<SddChecklistItem> AllItems =>
        Subsections.SelectMany(s => s.Items);

    /// <summary>
    /// Total number of checklist items in this module.
    /// Cached after first access; call <see cref="InvalidateCountCache"/> after bulk IsChecked mutations.
    /// Time complexity: O(M) where M is the number of subsections.
    /// </summary>
    public int TotalItems
    {
        get
        {
            // ??= operator: if _totalItems is null, compute and assign it.
            // Subsequent calls return the cached value without recalculation.
            _totalItems ??= Subsections.Sum(s => s.Items.Count);
            return _totalItems.Value;
        }
    }

    /// <summary>
    /// Number of checked (implemented) checklist items in this module.
    /// Cached after first access; call <see cref="InvalidateCountCache"/> after bulk IsChecked mutations.
    /// Time complexity: O(M*N) where M is subsections and N is average items per subsection.
    /// </summary>
    public int CheckedItems
    {
        get
        {
            // Count only items where IsChecked is true.
            // Caching prevents re-iteration on repeated reads.
            _checkedItems ??= Subsections.Sum(s => s.Items.Count(i => i.IsChecked));
            return _checkedItems.Value;
        }
    }

    /// <summary>
    /// Invalidates the TotalItems/CheckedItems cache.
    /// Must be called after any bulk mutation of <see cref="SddChecklistItem.IsChecked"/> flags.
    /// Failure to invalidate causes stale counts to be returned from subsequent property accesses.
    ///
    /// Usage:
    ///   foreach (var item in module.AllItems) item.IsChecked = ...;
    ///   module.InvalidateCountCache();
    ///   var checked = module.CheckedItems;  // Recomputed with new values
    /// </summary>
    public void InvalidateCountCache() => (_totalItems, _checkedItems) = (null, null);
}
