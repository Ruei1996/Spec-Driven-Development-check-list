namespace SddChecklist.Core.Models;

public class SddSubsection
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<SddChecklistItem> Items { get; set; } = new();
}

public class SddModule
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<SddSubsection> Subsections { get; set; } = new();

    // Lazy cache fields — populated on first access, invalidated when IsChecked flags change.
    // Without caching, TotalItems and CheckedItems each call SelectMany on every access,
    // which compounds to O(M*n) when accessed in loops across 18 modules.
    private int? _totalItems;
    private int? _checkedItems;

    /// <summary>Returns all checklist items across all subsections (deferred enumerable).</summary>
    public IEnumerable<SddChecklistItem> AllItems =>
        Subsections.SelectMany(s => s.Items);

    /// <summary>
    /// Total number of checklist items in this module.
    /// Cached after first access; call <see cref="InvalidateCountCache"/> after bulk IsChecked mutations.
    /// </summary>
    public int TotalItems
    {
        get
        {
            _totalItems ??= Subsections.Sum(s => s.Items.Count);
            return _totalItems.Value;
        }
    }

    /// <summary>
    /// Number of checked (implemented) checklist items in this module.
    /// Cached after first access; call <see cref="InvalidateCountCache"/> after bulk IsChecked mutations.
    /// </summary>
    public int CheckedItems
    {
        get
        {
            _checkedItems ??= Subsections.Sum(s => s.Items.Count(i => i.IsChecked));
            return _checkedItems.Value;
        }
    }

    /// <summary>
    /// Invalidates the TotalItems/CheckedItems cache.
    /// Must be called after any bulk mutation of <see cref="SddChecklistItem.IsChecked"/> flags.
    /// </summary>
    public void InvalidateCountCache() => (_totalItems, _checkedItems) = (null, null);
}
