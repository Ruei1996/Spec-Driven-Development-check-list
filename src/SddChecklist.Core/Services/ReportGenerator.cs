// ReportGenerator — converts analysis results into Markdown reports and saves to disk.
//
// Architecture: Markdown document builder with path validation and security hardening
// Responsibilities:
//   - Render ProjectAnalysisReport to professional Markdown format
//   - Serialize SddDocument to checklist Markdown
//   - Validate output paths to prevent path-traversal attacks
//   - Sanitize filenames and redact home directories
//   - Generate progress bars and summary tables
//
// Security considerations:
//   - ValidateOutputDirectory prevents writes to sensitive system locations (CWE-22)
//   - ToSafeFileName removes special characters to prevent shell injection
//   - RedactHomePath prevents leaking developer username/path in committed artifacts (CWE-200)
//   - Markup.Escape (in callers) prevents terminal injection in Spectre.Console output
//
// File output:
//   - Two files per analysis: report + checklist
//   - Timestamps prevent overwriting previous runs (YYYYmmdd-HHmm format)
//   - Files are readable Markdown, suitable for git commits and documentation
//
// Usage:
//   var generator = new ReportGenerator();
//   var (reportPath, sddPath) = generator.SaveOutputs(report, outputDir);
//   var markdown = generator.GenerateAnalysisReportMarkdown(report);

using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

/// <summary>
/// Converts analysis results and SDD documents into Markdown files and writes them to disk.
/// </summary>
public class ReportGenerator
{
    private readonly SddMarkdownParser _parser = new();

    // ── Markdown generation ───────────────────────────────────────────────────

    /// <summary>
    /// Renders a full SDD analysis report as a Markdown string.
    ///
    /// Parameters:
    ///   - report: the ProjectAnalysisReport to render
    ///
    /// Returns:
    ///   - Markdown string with coverage summary, module analysis, and detailed findings
    ///
    /// Content sections:
    ///   1. Metadata header (project name, path, technologies, file count)
    ///   2. Partial result warning (if applicable)
    ///   3. Overall coverage bar
    ///   4. Module summary table
    ///   5. Overall assessment (pros, cons, suggestions)
    ///   6. Module-by-module analysis (one heading per module)
    ///   7. Scanned files list (collapsible)
    /// </summary>
    public string GenerateAnalysisReportMarkdown(ProjectAnalysisReport report)
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("# SDD Analysis Report");
        sb.AppendLine();
        sb.AppendLine($"**Project:** {report.ProjectName}");

        // Strip the user's home directory prefix to avoid leaking username/filesystem layout
        // in committed report files (e.g. /Users/alice/projects/foo → ~/projects/foo).
        // This is a privacy/security practice for reports that might be shared or archived
        // (CWE-200: Information Exposure).
        // home is declared here so it can be reused by the scanned-files list below.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var displayPath = RedactHomePath(report.ProjectPath, home);
        sb.AppendLine($"**Path:** `{displayPath}`");
        sb.AppendLine($"**Analyzed:** {report.AnalyzedAt:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine($"**Technologies:** {string.Join(", ", report.DetectedTechnologies)}");
        sb.AppendLine($"**Files Scanned:** {report.ScannedFiles.Count}");
        sb.AppendLine();

        // Prominent warning when one or more AI analysis groups timed out.
        // GitHub-flavoured markdown [!WARNING] syntax is supported by GitHub, GitLab, and many
        // other platforms. This prevents the reader from treating a partial 0%-coverage document
        // as authoritative.
        if (report.IsPartialResult)
        {
            sb.AppendLine("---");
            sb.AppendLine();
            // [!WARNING] is GitHub-flavored markdown that renders as a distinct warning box.
            // This is more visually prominent than a plain blockquote.
            sb.AppendLine("> [!WARNING]");
            sb.AppendLine("> **PARTIAL RESULT** — the following module groups timed out and produced no analysis data.");
            sb.AppendLine($"> Skipped: **{string.Join(", ", report.SkippedModuleGroups)}**");
            sb.AppendLine("> Coverage figures are understated. Re-run with a faster model (`gpt-4o-mini`) or a higher timeout.");
            sb.AppendLine();
        }

        // Overall coverage bar
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Overall Coverage");
        sb.AppendLine();

        var pct = report.CoveragePercentage;
        var bar = BuildProgressBar(pct, 30);

        sb.AppendLine("```");
        sb.AppendLine($"  Coverage:  {bar} {pct:F1}%");
        sb.AppendLine($"  Checked:   {report.TotalChecked} / {report.TotalItems} items");
        sb.AppendLine("```");
        sb.AppendLine();

        // Module summary table
        sb.AppendLine("## Module Summary");
        sb.AppendLine();
        sb.AppendLine("| Module | Implemented | Total | % |");
        sb.AppendLine("|--------|-------------|-------|---|");

        foreach (var module in report.SddDocument.Modules)
        {
            var modulePct = module.TotalItems > 0
                ? (double)module.CheckedItems / module.TotalItems * 100
                : 0;
            var statusIcon = modulePct >= 80 ? "✅" : modulePct >= 40 ? "⚠️" : "❌";
            sb.AppendLine(
                $"| {statusIcon} M{module.Number} {module.Name} | {module.CheckedItems} | {module.TotalItems} | {modulePct:F0}% |");
        }

        sb.AppendLine();

        // Overall pros / cons / suggestions
        if (report.OverallPros.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("## Overall Assessment");
            sb.AppendLine();
            sb.AppendLine("### Strengths");
            foreach (var pro in report.OverallPros)
                sb.AppendLine($"- ✅ {pro}");
            sb.AppendLine();
        }

        if (report.OverallCons.Count > 0)
        {
            sb.AppendLine("### Weaknesses");
            foreach (var con in report.OverallCons)
                sb.AppendLine($"- ❌ {con}");
            sb.AppendLine();
        }

        if (report.OverallSuggestions.Count > 0)
        {
            sb.AppendLine("### Priority Improvements");
            for (int i = 0; i < report.OverallSuggestions.Count; i++)
                sb.AppendLine($"{i + 1}. {report.OverallSuggestions[i]}");
            sb.AppendLine();
        }

        // Per-module detail
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Module-by-Module Analysis");
        sb.AppendLine();

        foreach (var moduleResult in report.ModuleResults)
        {
            sb.AppendLine($"### Module {moduleResult.ModuleNumber}: {moduleResult.ModuleName}");
            sb.AppendLine();

            if (moduleResult.GoodPractices.Count > 0)
            {
                sb.AppendLine("**Good Practices Observed:**");
                foreach (var gp in moduleResult.GoodPractices)
                    sb.AppendLine($"- ✅ {gp}");
                sb.AppendLine();
            }

            if (moduleResult.Pros.Count > 0)
            {
                sb.AppendLine("**Pros:**");
                foreach (var pro in moduleResult.Pros)
                    sb.AppendLine($"- {pro}");
                sb.AppendLine();
            }

            if (moduleResult.Cons.Count > 0)
            {
                sb.AppendLine("**Cons:**");
                foreach (var con in moduleResult.Cons)
                    sb.AppendLine($"- {con}");
                sb.AppendLine();
            }

            if (moduleResult.Suggestions.Count > 0)
            {
                sb.AppendLine("**Suggestions:**");
                foreach (var s in moduleResult.Suggestions)
                    sb.AppendLine($"- 💡 {s}");
                sb.AppendLine();
            }

            if (moduleResult.ImplementedItems.Count > 0)
            {
                sb.AppendLine("<details>");
                sb.AppendLine("<summary>Implemented Items</summary>");
                sb.AppendLine();
                foreach (var item in moduleResult.ImplementedItems)
                    sb.AppendLine($"- ✅ {item}");
                sb.AppendLine();
                sb.AppendLine("</details>");
                sb.AppendLine();
            }

            if (moduleResult.MissingItems.Count > 0)
            {
                sb.AppendLine("<details>");
                sb.AppendLine("<summary>Missing / Not Implemented</summary>");
                sb.AppendLine();
                foreach (var item in moduleResult.MissingItems)
                    sb.AppendLine($"- ❌ {item}");
                sb.AppendLine();
                sb.AppendLine("</details>");
                sb.AppendLine();
            }
        }

        // Scanned files list (collapsible)
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine("<summary>Scanned Files</summary>");
        sb.AppendLine();
        // CWE-200 fix: apply the same home-directory redaction used for ProjectPath above,
        // so that absolute paths (e.g. /Users/alice/project/src/Foo.cs) are not exposed in
        // committed report artifacts — they are emitted as ~/project/src/Foo.cs instead.
        foreach (var file in report.ScannedFiles)
            sb.AppendLine($"- `{RedactHomePath(file, home)}`");
        sb.AppendLine();
        sb.AppendLine("</details>");

        return sb.ToString();
    }

    /// <summary>
    /// Serialises a <see cref="SddDocument"/> back to Markdown format.
    ///
    /// Parameters:
    ///   - doc: the SddDocument to serialize
    ///
    /// Returns:
    ///   - Markdown string in SDD checklist format
    /// </summary>
    public string GenerateSddDocument(SddDocument doc) => _parser.ToMarkdown(doc);

    // ── File I/O ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Writes both the analysis report and the SDD checklist document to
    /// <paramref name="outputDirectory"/> and returns the two file paths.
    /// The output directory is validated to prevent path-traversal writes.
    ///
    /// Parameters:
    ///   - report: the ProjectAnalysisReport to save
    ///   - outputDirectory: directory to write files to (validated for safety)
    ///
    /// Returns:
    ///   - (reportPath, sddPath): absolute paths of the written files
    ///
    /// File naming:
    ///   - SDD-Report-{safeName}-{yyyymmdd-HHmm}.md
    ///   - SDD-Checklist-{safeName}-{yyyymmdd-HHmm}.md
    ///
    /// Side effects:
    ///   - Creates outputDirectory if it doesn't exist
    ///   - Writes two Markdown files
    /// </summary>
    public (string reportPath, string sddPath) SaveOutputs(
        ProjectAnalysisReport report,
        string outputDirectory)
    {
        outputDirectory = ValidateOutputDirectory(outputDirectory);
        Directory.CreateDirectory(outputDirectory);

        var timestamp = report.AnalyzedAt.ToString("yyyyMMdd-HHmm");
        var safeName = ToSafeFileName(report.ProjectName);

        var reportPath = Path.Combine(outputDirectory, $"SDD-Report-{safeName}-{timestamp}.md");
        var sddPath    = Path.Combine(outputDirectory, $"SDD-Checklist-{safeName}-{timestamp}.md");

        File.WriteAllText(reportPath, GenerateAnalysisReportMarkdown(report));
        File.WriteAllText(sddPath,    GenerateSddDocument(report.SddDocument));

        return (reportPath, sddPath);
    }

    /// <summary>
    /// Writes the planning SDD document to <paramref name="outputDirectory"/>
    /// and returns the file path.
    /// The output directory is validated to prevent path-traversal writes.
    ///
    /// Parameters:
    ///   - doc: the SddDocument to save
    ///   - outputDirectory: directory to write file to (validated for safety)
    ///
    /// Returns:
    ///   - Absolute path of the written file
    ///
    /// File naming:
    ///   - SDD-Plan-{safeName}-{yyyymmdd-HHmm}.md
    ///
    /// Side effects:
    ///   - Creates outputDirectory if it doesn't exist
    ///   - Writes one Markdown file
    /// </summary>
    public string SavePlanningDocument(SddDocument doc, string outputDirectory)
    {
        outputDirectory = ValidateOutputDirectory(outputDirectory);
        Directory.CreateDirectory(outputDirectory);

        var timestamp = doc.GeneratedAt.ToString("yyyyMMdd-HHmm");
        var safeName  = ToSafeFileName(doc.ProjectName);

        var sddPath = Path.Combine(outputDirectory, $"SDD-Plan-{safeName}-{timestamp}.md");
        File.WriteAllText(sddPath, GenerateSddDocument(doc));

        return sddPath;
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Converts a project name to a file-system-safe string.
    /// Letters, digits, and hyphens are kept; everything else becomes '_'.
    /// Used by both SaveOutputs and SavePlanningDocument to ensure consistent naming.
    ///
    /// Parameters:
    ///   - name: the project name or filename to sanitize
    ///
    /// Returns:
    ///   - Sanitized string with special characters removed
    ///
    /// Examples:
    ///   "My Cool Project" → "My_Cool_Project"
    ///   "api-server/v2" → "api-server_v2"
    /// </summary>
    internal static string ToSafeFileName(string name)
    {
        // Use a char array to avoid boxing each character when filtering.
        // string.Concat(IEnumerable<char>) would box every char before calling ToString — O(n) allocations.
        // A direct loop assignment is allocation-free (CWE-400 memory efficiency).
        var chars = new char[name.Length];
        for (var i = 0; i < name.Length; i++)
            chars[i] = char.IsLetterOrDigit(name[i]) || name[i] == '-' ? name[i] : '_';
        return new string(chars);
    }

    /// <summary>
    /// Resolves <paramref name="outputDirectory"/> to an absolute path and verifies
    /// it falls within the user's home directory or the current working directory.
    /// Throws <see cref="ArgumentException"/> if the path escapes the allowed base,
    /// preventing path-traversal writes to sensitive system locations (CWE-22).
    ///
    /// Parameters:
    ///   - outputDirectory: path to validate (may be relative)
    ///
    /// Returns:
    ///   - Absolute, canonical path
    ///
    /// Exceptions:
    ///   - ArgumentException: if path is outside allowed base directories
    ///
    /// Allowed base paths:
    ///   - User's home directory (~)
    ///   - Current working directory (.)
    /// </summary>
    internal static string ValidateOutputDirectory(string outputDirectory)
    {
        var canonical = Path.GetFullPath(outputDirectory);

        // Accept any path under the user's home directory or the current working directory.
        // This guard prevents an attacker from specifying "../../../etc/passwd" or similar.
        // We check both home dir (typical CLI tool output location) and CWD (project-local reports).
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var cwd  = Directory.GetCurrentDirectory();

        // Append trailing separator before prefix-matching to prevent the collision where
        // /home/alice_evil would incorrectly match the allowed base /home/alice (CWE-22).
        // Also allow the exact base paths themselves using exact equality checks.
        var homeSep = home.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var cwdSep  = cwd.TrimEnd(Path.DirectorySeparatorChar)  + Path.DirectorySeparatorChar;

        var underHome = canonical.StartsWith(homeSep, StringComparison.OrdinalIgnoreCase)
                     || canonical.Equals(home, StringComparison.OrdinalIgnoreCase);
        var underCwd  = canonical.StartsWith(cwdSep, StringComparison.OrdinalIgnoreCase)
                     || canonical.Equals(cwd,  StringComparison.OrdinalIgnoreCase);

        if (!underHome && !underCwd)
        {
            throw new ArgumentException(
                $"Output directory '{canonical}' is outside the allowed base paths. " +
                $"Use a path under your home directory or current working directory.");
        }

        return canonical;
    }

    /// <summary>
    /// Replaces a leading home-directory prefix in <paramref name="path"/> with <c>~</c>
    /// so that committed Markdown artifacts do not expose the developer's OS username or
    /// filesystem layout (CWE-200 Information Exposure fix).
    ///
    /// Parameters:
    ///   - path: absolute path to redact
    ///   - home: home directory path (from Environment.GetFolderPath)
    ///
    /// Returns:
    ///   - Path with home dir replaced by ~ (e.g., ~/project/src/Foo.cs)
    ///   - Original path if it doesn't start with home
    ///
    /// Examples:
    ///   ("/Users/alice/project/src/Foo.cs", "/Users/alice") → "~/project/src/Foo.cs"
    ///   ("/var/log/app.log", "/Users/alice") → "/var/log/app.log"
    /// </summary>
    private static string RedactHomePath(string path, string home)
    {
        if (string.IsNullOrEmpty(home)) return path;
        var homeTrimmed = home.TrimEnd(Path.DirectorySeparatorChar);
        if (path.StartsWith(homeTrimmed, StringComparison.OrdinalIgnoreCase))
            return "~" + path[homeTrimmed.Length..];
        return path;
    }

    /// <summary>
    /// Renders a fixed-width ASCII progress bar of <paramref name="width"/> characters.
    /// Uses <see cref="string.Create"/> to fill the bar in a single allocation instead of
    /// constructing two separate <c>new string(char, count)</c> instances and concatenating them.
    /// O(width) time, O(width) space — called once per report render.
    ///
    /// Parameters:
    ///   - percentage: coverage percentage (0–100)
    ///   - width: character width of the bar (excluding brackets)
    ///
    /// Returns:
    ///   - Formatted progress bar string (e.g., "[████████░░░░░░░░░░░░]")
    ///
    /// Example:
    ///   BuildProgressBar(65.0, 10) → "[██████░░░░]"
    /// </summary>
    internal static string BuildProgressBar(double percentage, int width)
    {
        var filled = (int)(percentage / 100 * width);
        // string.Create writes directly into the backing buffer: one allocation for the
        // whole bar string (including the two bracket characters) instead of three
        // (filled string + empty string + concatenated result).
        return string.Create(width + 2, (filled, width), static (span, state) =>
        {
            span[0] = '[';
            span[^1] = ']';
            span[1..(state.filled + 1)].Fill('█');
            span[(state.filled + 1)..^1].Fill('░');
        });
    }
}
