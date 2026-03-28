namespace SddChecklist.Core.Models;

/// <summary>
/// Per-module findings produced by a single AI analysis batch call.
/// Populated by <c>ProjectAnalyzerService.ParseAnalysisResponse</c> and
/// written into the Markdown report by <c>ReportGenerator</c>.
/// </summary>
public class ModuleAnalysisResult
{
    /// <summary>Chinese numeral module identifier, e.g. "一".</summary>
    public string ModuleNumber { get; set; } = string.Empty;

    /// <summary>Module display name, e.g. "CRUD Operations".</summary>
    public string ModuleName { get; set; } = string.Empty;

    /// <summary>Formatted strings ("M1.1.1: description") for requirements the AI found evidence for.</summary>
    public List<string> ImplementedItems { get; set; } = new();

    /// <summary>Formatted strings for requirements with no observed evidence.</summary>
    public List<string> MissingItems { get; set; } = new();

    /// <summary>Positive observations reported by the AI for this module.</summary>
    public List<string> Pros { get; set; } = new();

    /// <summary>Negative observations or gaps reported by the AI.</summary>
    public List<string> Cons { get; set; } = new();

    /// <summary>Actionable improvement suggestions from the AI.</summary>
    public List<string> Suggestions { get; set; } = new();

    /// <summary>Noteworthy engineering practices the AI identified as exemplary.</summary>
    public List<string> GoodPractices { get; set; } = new();
}

/// <summary>
/// Top-level result object produced by <c>ProjectAnalyzerService.AnalyzeAsync</c>.
/// Aggregates the scanned file list, detected technologies, per-module AI findings,
/// and the annotated <see cref="SddDocument"/> ready for report generation.
/// </summary>
public class ProjectAnalysisReport
{
    /// <summary>Absolute path of the analysed project root directory.</summary>
    public string ProjectPath { get; set; } = string.Empty;

    /// <summary>Friendly project name (last path segment of ProjectPath).</summary>
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the analysis was run.</summary>
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Absolute paths of all source files included in the scan.</summary>
    public List<string> ScannedFiles { get; set; } = new();

    /// <summary>Technology names inferred from file extensions and config files.</summary>
    public List<string> DetectedTechnologies { get; set; } = new();

    /// <summary>Per-module analysis results in the order the module groups were processed.</summary>
    public List<ModuleAnalysisResult> ModuleResults { get; set; } = new();

    /// <summary>Cross-module strengths identified in the overall summary call.</summary>
    public List<string> OverallPros { get; set; } = new();

    /// <summary>Cross-module weaknesses identified in the overall summary call.</summary>
    public List<string> OverallCons { get; set; } = new();

    /// <summary>Top priority improvements recommended across all modules.</summary>
    public List<string> OverallSuggestions { get; set; } = new();

    /// <summary>The annotated SDD document with IsChecked flags applied by the AI.</summary>
    public SddDocument SddDocument { get; set; } = new();

    // ── Reliability flags ─────────────────────────────────────────────────────

    /// <summary>
    /// True when at least one module-group AI call timed out and its results are absent.
    /// The report is still usable but coverage figures are understated.
    /// Persisted to the saved markdown as a prominent warning.
    ///
    /// IsPartialResult is a quick boolean gate so callers can do a single check:
    /// "if (report.IsPartialResult) { warn and skip commit }" without needing to iterate
    /// SkippedModuleGroups. Human-readable details are in SkippedModuleGroups.
    /// </summary>
    public bool IsPartialResult { get; set; }

    /// <summary>
    /// Labels of module groups that timed out and produced no analysis data.
    /// Empty when <see cref="IsPartialResult"/> is false.
    ///
    /// Stored separately from IsPartialResult because users need the specific group names
    /// to understand what coverage is missing and how to rerun (e.g. try a faster model).
    /// </summary>
    public List<string> SkippedModuleGroups { get; set; } = new();

    // ── Convenience delegations into SddDocument ──────────────────────────────

    // These short properties allow callers to access common report metrics without
    // needing to traverse through SddDocument, avoiding repeated .SddDocument.CheckedItems
    // chains that are verbose and error-prone.
    public int TotalChecked => SddDocument.CheckedItems;
    public int TotalItems   => SddDocument.TotalItems;
    public double CoveragePercentage => SddDocument.CompletionPercentage;
}
