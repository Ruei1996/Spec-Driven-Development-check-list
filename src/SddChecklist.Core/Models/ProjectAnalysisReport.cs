// ProjectAnalysisReport — top-level result object from SDD project analysis.
//
// Architecture: Aggregate containing scanned metadata, per-module findings, and annotated SDD
// Responsibilities:
//   - Holds project path, scanned files list, and detected technologies
//   - Aggregates per-module AI analysis results
//   - Contains overall cross-module summary (pros, cons, suggestions)
//   - Tracks partial results (timeouts) to prevent auto-commit of incomplete data
//   - Provides convenience delegations to SddDocument for coverage metrics
//
// Produced by: ProjectAnalyzerService.AnalyzeAsync
// Consumed by: ReportGenerator (for markdown output) and AnalyzeCommand (for display + git commit)
//
// Reliability flags:
//   - IsPartialResult: set to true if at least one module group timed out
//   - SkippedModuleGroups: list of group labels that timed out (e.g., "CRUD, Auth, UI, Visualization")
//   - Both flags allow callers to decide whether to commit partial results or retry
//
// Usage:
//   var report = await analyzer.AnalyzeAsync(path, progress, ct);
//   if (report.IsPartialResult) {
//       Console.WriteLine($"Warning: skipped {report.SkippedModuleGroups}");
//       // Don't auto-commit incomplete data
//   }
//   var coverage = report.CoveragePercentage;  // Delegates to SddDocument.CompletionPercentage

namespace SddChecklist.Core.Models;

/// <summary>
/// Per-module findings produced by a single AI analysis batch call.
/// Populated by <c>ProjectAnalyzerService.ParseAnalysisResponse</c> and
/// written into the Markdown report by <c>ReportGenerator</c>.
/// </summary>
public class ModuleAnalysisResult
{
    /// <summary>
    /// Chinese numeral module identifier, e.g. "一".
    /// Used to match module results back to the SddDocument.Modules list.
    /// </summary>
    public string ModuleNumber { get; set; } = string.Empty;

    /// <summary>Module display name, e.g. "CRUD Operations".</summary>
    public string ModuleName { get; set; } = string.Empty;

    /// <summary>
    /// Formatted strings ("M1.1.1: description") for requirements the AI found evidence for.
    /// These items will be checked (IsChecked = true) in the final SddDocument.
    /// </summary>
    public List<string> ImplementedItems { get; set; } = new();

    /// <summary>
    /// Formatted strings for requirements with no observed evidence in the scanned code.
    /// These items remain unchecked in the final SddDocument.
    /// </summary>
    public List<string> MissingItems { get; set; } = new();

    /// <summary>
    /// Positive observations reported by the AI for this module.
    /// Example: "Strong validation on input parameters"
    /// Rendered in the "Pros" section of the analysis report.
    /// </summary>
    public List<string> Pros { get; set; } = new();

    /// <summary>
    /// Negative observations or gaps reported by the AI.
    /// Example: "No error handling in critical path"
    /// Rendered in the "Cons" section of the analysis report.
    /// </summary>
    public List<string> Cons { get; set; } = new();

    /// <summary>
    /// Actionable improvement suggestions from the AI for this module.
    /// Example: "Add circuit breaker pattern for external API calls"
    /// Rendered in the "Suggestions" section of the analysis report.
    /// </summary>
    public List<string> Suggestions { get; set; } = new();

    /// <summary>
    /// Noteworthy engineering practices the AI identified as exemplary in this module.
    /// Example: "Clean repository pattern implementation"
    /// Rendered in the "Good Practices Observed" section of the analysis report.
    /// </summary>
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

    /// <summary>
    /// Friendly project name (last path segment of ProjectPath).
    /// Used as a prefix in generated report filenames.
    /// </summary>
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the analysis was run.</summary>
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Absolute paths of all source files included in the scan.
    /// Excludes ignored directories (node_modules, .git, bin, obj, etc.)
    /// and files larger than MaxFileSizeBytes.
    /// </summary>
    public List<string> ScannedFiles { get; set; } = new();

    /// <summary>
    /// Technology names inferred from file extensions and config files.
    /// Examples: "TypeScript", "React", "Docker", "Jest", "ASP.NET Core"
    /// Used by the AI to contextualize its analysis and displayed in the report.
    /// </summary>
    public List<string> DetectedTechnologies { get; set; } = new();

    /// <summary>
    /// Per-module analysis results in the order the module groups were processed.
    /// Each result contains the AI's findings for a subset of modules grouped by keyword similarity.
    /// </summary>
    public List<ModuleAnalysisResult> ModuleResults { get; set; } = new();

    /// <summary>Cross-module strengths identified in the overall summary call.</summary>
    public List<string> OverallPros { get; set; } = new();

    /// <summary>Cross-module weaknesses identified in the overall summary call.</summary>
    public List<string> OverallCons { get; set; } = new();

    /// <summary>Top priority improvements recommended across all modules.</summary>
    public List<string> OverallSuggestions { get; set; } = new();

    /// <summary>
    /// The annotated SDD document with IsChecked flags applied by the AI analysis.
    /// This is the primary output of the analysis pipeline — a complete specification
    /// showing which requirements have been verified as implemented.
    /// </summary>
    public SddDocument SddDocument { get; set; } = new();

    // ── Reliability flags ─────────────────────────────────────────────────────

    /// <summary>
    /// True when at least one module-group AI call timed out and its results are absent.
    /// The report is still usable but coverage figures are understated.
    /// Persisted to the saved markdown as a prominent [!WARNING] block.
    ///
    /// IsPartialResult is a quick boolean gate so callers can do a single check:
    /// "if (report.IsPartialResult) { warn and skip commit }" without needing to iterate
    /// SkippedModuleGroups. Human-readable details are in SkippedModuleGroups.
    ///
    /// Usage:
    ///   if (report.IsPartialResult) {
    ///       Console.WriteLine("Coverage is understated due to timeouts");
    ///       // Don't auto-commit incomplete data
    ///   }
    /// </summary>
    public bool IsPartialResult { get; set; }

    /// <summary>
    /// Labels of module groups that timed out and produced no analysis data.
    /// Empty when <see cref="IsPartialResult"/> is false.
    /// Examples: "CRUD, Auth, UI, Visualization" or "Performance, Database, Payments, Monitoring"
    ///
    /// Stored separately from IsPartialResult because users need the specific group names
    /// to understand what coverage is missing and how to rerun (e.g. try a faster model).
    /// </summary>
    public List<string> SkippedModuleGroups { get; set; } = new();

    // ── Convenience delegations into SddDocument ──────────────────────────────

    /// <summary>
    /// Number of items that have been marked as implemented (IsChecked = true).
    /// Delegates to SddDocument.CheckedItems.
    /// </summary>
    public int TotalChecked => SddDocument.CheckedItems;

    /// <summary>
    /// Total number of items in the SDD specification across all modules.
    /// Delegates to SddDocument.TotalItems.
    /// </summary>
    public int TotalItems   => SddDocument.TotalItems;

    /// <summary>
    /// Coverage percentage (0–100) as a double.
    /// Delegates to SddDocument.CompletionPercentage.
    /// These short properties allow callers to access common metrics without
    /// traversing through .SddDocument, avoiding verbose and error-prone chains.
    /// </summary>
    public double CoveragePercentage => SddDocument.CompletionPercentage;
}
