namespace SddChecklist.Core.Models;

public class SddDocument
{
    public string ProjectName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string GeneratedBy { get; set; } = "SDD Checklist Tool";
    public List<SddModule> Modules { get; set; } = new();

    public int TotalItems => Modules.Sum(m => m.TotalItems);
    public int CheckedItems => Modules.Sum(m => m.CheckedItems);
    public double CompletionPercentage =>
        TotalItems > 0 ? Math.Round((double)CheckedItems / TotalItems * 100, 1) : 0;
}
