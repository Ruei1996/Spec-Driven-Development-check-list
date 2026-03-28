namespace SddChecklist.Core.Models;

public class ModuleAnalysisResult
{
    public string ModuleNumber { get; set; } = string.Empty;
    public string ModuleName { get; set; } = string.Empty;
    public List<string> ImplementedItems { get; set; } = new();
    public List<string> MissingItems { get; set; } = new();
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public List<string> GoodPractices { get; set; } = new();
}

public class ProjectAnalysisReport
{
    public string ProjectPath { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;
    public List<string> ScannedFiles { get; set; } = new();
    public List<string> DetectedTechnologies { get; set; } = new();
    public List<ModuleAnalysisResult> ModuleResults { get; set; } = new();
    public List<string> OverallPros { get; set; } = new();
    public List<string> OverallCons { get; set; } = new();
    public List<string> OverallSuggestions { get; set; } = new();
    public SddDocument SddDocument { get; set; } = new();

    public int TotalChecked => SddDocument.CheckedItems;
    public int TotalItems => SddDocument.TotalItems;
    public double CoveragePercentage => SddDocument.CompletionPercentage;
}
