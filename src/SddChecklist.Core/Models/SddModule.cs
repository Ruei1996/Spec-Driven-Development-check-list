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

    public IEnumerable<SddChecklistItem> AllItems =>
        Subsections.SelectMany(s => s.Items);

    public int TotalItems => AllItems.Count();
    public int CheckedItems => AllItems.Count(i => i.IsChecked);
}
