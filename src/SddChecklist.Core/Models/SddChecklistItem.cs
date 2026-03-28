namespace SddChecklist.Core.Models;

public class SddChecklistItem
{
    public string Id { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsChecked { get; set; }
    public string? Evidence { get; set; }
    public string? Notes { get; set; }
}
