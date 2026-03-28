namespace SddChecklist.Core.Models;

public class SddDocument
{
    public string ProjectName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string GeneratedBy { get; set; } = "SDD Checklist Tool";
    public List<SddModule> Modules { get; set; } = new();

    /// <summary>Sum of TotalItems across all modules. O(M) after SddModule caching.</summary>
    public int TotalItems => Modules.Sum(m => m.TotalItems);

    /// <summary>Sum of CheckedItems across all modules. O(M) after SddModule caching.</summary>
    public int CheckedItems => Modules.Sum(m => m.CheckedItems);

    /// <summary>
    /// Percentage of checked items (0–100, rounded to 1 decimal).
    /// Captures TotalItems in a local to avoid calling the property twice.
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
