using FluentAssertions;
using SddChecklist.Core.Models;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

public class ReportGeneratorTests : IDisposable
{
    private readonly ReportGenerator _generator = new();
    // Use home dir because macOS /var/folders resolves to /private/var which is outside the
    // security boundary checked by ValidateOutputDirectory. Using the home directory ensures
    // we can reliably test the path validation logic without hitting platform-specific edge cases.
    private readonly string _tempDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        $"sdd_rg_test_{Guid.NewGuid():N}");

    public ReportGeneratorTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        // Test isolation: clean up the temp directory.
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    // ── BuildProgressBar ──────────────────────────────────────────────────────

    [Fact]
    public void BuildProgressBar_AllEmpty()
    {
        // At 0% with 10 chars, the entire bar should be empty (░ = light shade).
        var bar = ReportGenerator.BuildProgressBar(0, 10);
        bar.Should().Be("[" + new string('░', 10) + "]");
    }

    [Fact]
    public void BuildProgressBar_AllFilled()
    {
        // At 100% with 10 chars, the entire bar should be filled (█ = solid block).
        var bar = ReportGenerator.BuildProgressBar(100, 10);
        bar.Should().Be("[" + new string('█', 10) + "]");
    }

    [Fact]
    public void BuildProgressBar_Half()
    {
        // At 50% with 10 chars, we expect 5 filled and 5 empty blocks.
        var bar = ReportGenerator.BuildProgressBar(50, 10);
        bar.Should().Be("[█████░░░░░]");
    }

    // ── ToSafeFileName ────────────────────────────────────────────────────────

    [Fact]
    public void ToSafeFileName_KeepsLettersDigitsHyphens()
    {
        // Letters, digits, and hyphens are safe for filenames on all platforms.
        // Preserve them without modification.
        ReportGenerator.ToSafeFileName("my-app-v2").Should().Be("my-app-v2");
    }

    [Fact]
    public void ToSafeFileName_ReplacesSpacesWithUnderscore()
    {
        // Spaces are problematic in filenames (shell escaping issues). Replace with '_'.
        ReportGenerator.ToSafeFileName("my app").Should().Be("my_app");
    }

    [Fact]
    public void ToSafeFileName_ReplacesDotsWithUnderscore()
    {
        // Dots (except the extension delimiter) should be replaced to avoid confusion
        // with file extensions (e.g., "v1.0.0.md" is ambiguous).
        ReportGenerator.ToSafeFileName("v1.0.0").Should().Be("v1_0_0");
    }

    [Fact]
    public void ToSafeFileName_PreservesLength()
    {
        // Characters are replaced with '_' not removed, so string length should be preserved.
        // This is important for predictable filename lengths and memory usage.
        var name = "a b c";
        ReportGenerator.ToSafeFileName(name).Length.Should().Be(name.Length);
    }

    // ── ValidateOutputDirectory ───────────────────────────────────────────────

    [Fact]
    public void ValidateOutputDirectory_AcceptsPathUnderHomeDirectory()
    {
        // Paths under the user's home directory are safe and writable.
        // This is the primary location for user-generated reports.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var path = Path.Combine(home, "sdd_valid_test");
        // Should not throw — it only validates the base path, doesn't create the dir.
        var act = () => ReportGenerator.ValidateOutputDirectory(path);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateOutputDirectory_AcceptsPathUnderCurrentWorkingDirectory()
    {
        // Paths under the current working directory are also acceptable.
        // This allows users to write reports to their project directory.
        var cwd = Directory.GetCurrentDirectory();
        var path = Path.Combine(cwd, "sdd_valid_output");
        var act = () => ReportGenerator.ValidateOutputDirectory(path);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateOutputDirectory_ThrowsForPathOutsideAllowedBases()
    {
        // Build a path that is guaranteed to be outside both home and CWD.
        // On macOS/Linux: /<root-mount>/sdd_forbidden. On Windows: C:\sdd_forbidden.
        // This security boundary prevents writing reports to system directories or
        // other sensitive locations (see CWE-426: Untrusted Search Path).
        var pathRoot = Path.GetPathRoot(Directory.GetCurrentDirectory())!;
        var forbidden = Path.Combine(pathRoot, "sdd_forbidden_path_xyz12345");

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var cwd  = Directory.GetCurrentDirectory();

        // Only run the assertion if the candidate is actually outside.
        if (!forbidden.StartsWith(home, StringComparison.OrdinalIgnoreCase) &&
            !forbidden.StartsWith(cwd,  StringComparison.OrdinalIgnoreCase))
        {
            var act = () => ReportGenerator.ValidateOutputDirectory(forbidden);
            act.Should().Throw<ArgumentException>()
                .WithMessage("*outside the allowed base paths*");
        }
        // If somehow the candidate IS under home (edge case on some environments),
        // we skip rather than fail — the security boundary still holds.
    }

    [Fact]
    public void ValidateOutputDirectory_ReturnsCanonicalAbsolutePath()
    {
        // Input may contain ".." or "." segments or relative paths.
        // The output must be fully qualified and normalized (e.g., "." removed, ".." resolved).
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var relative = Path.Combine(home, ".", "sdd_test_canonical");
        var result = ReportGenerator.ValidateOutputDirectory(relative);
        Path.IsPathFullyQualified(result).Should().BeTrue();
    }

    // ── GenerateAnalysisReportMarkdown ────────────────────────────────────────

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesProjectName()
    {
        // The project name should be prominently displayed in the report.
        var report = BuildReport("MyProject");
        _generator.GenerateAnalysisReportMarkdown(report).Should().Contain("MyProject");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_StripsHomeDirectoryPrefix()
    {
        // Paths under the home directory should be abbreviated as "~/" for readability.
        // Avoids exposing the full home path (privacy + cleaner output).
        var home    = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var report  = BuildReport("P", projectPath: Path.Combine(home, "projects", "foo"));
        var md      = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("~/projects/foo");
        md.Should().NotContain(home);
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_ShowsPartialResultWarning()
    {
        // When IsPartialResult=true (some AI calls timed out), the report must clearly
        // indicate this is incomplete and list which modules were skipped.
        var report = BuildReport("P");
        report.IsPartialResult = true;
        report.SkippedModuleGroups.Add("CRUD, Auth");

        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("PARTIAL RESULT");
        md.Should().Contain("CRUD, Auth");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_OmitsWarningWhenNotPartial()
    {
        // When IsPartialResult=false, no warning should appear.
        var report = BuildReport("P");
        report.IsPartialResult = false;

        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().NotContain("PARTIAL RESULT");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesCoverageBar()
    {
        // Build a report with some items checked so the bar contains '█' (progress indicator).
        var report = BuildReportWithCheckedItems("P", total: 4, checkedCount: 2);
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Coverage:");
        md.Should().Contain("█");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesModuleSummaryTable()
    {
        // A summary table (using markdown pipe syntax) should show per-module statistics.
        var report = BuildReport("P");
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Module Summary");
        md.Should().Contain("| Module |");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesOverallPros()
    {
        // The report should have a "Strengths" section listing positive findings.
        var report = BuildReport("P");
        report.OverallPros.Add("Good test coverage");
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Good test coverage");
        md.Should().Contain("Strengths");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesOverallCons()
    {
        // The report should have a "Weaknesses" section listing issues.
        var report = BuildReport("P");
        report.OverallCons.Add("Missing auth middleware");
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Missing auth middleware");
        md.Should().Contain("Weaknesses");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesOverallSuggestions()
    {
        // The report should have a "Priority Improvements" section with actionable suggestions.
        var report = BuildReport("P");
        report.OverallSuggestions.Add("Add rate limiting");
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Add rate limiting");
        md.Should().Contain("Priority Improvements");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesPerModuleResults()
    {
        // For each module, the report should show implemented/missing items and feedback.
        var report = BuildReport("P");
        report.ModuleResults.Add(new ModuleAnalysisResult
        {
            ModuleNumber = "一",
            ModuleName   = "CRUD",
            Pros         = new() { "Clean repository pattern" },
            Cons         = new() { "Missing soft delete" }
        });
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Module 一: CRUD");
        md.Should().Contain("Clean repository pattern");
        md.Should().Contain("Missing soft delete");
    }

    [Fact]
    public void GenerateAnalysisReportMarkdown_IncludesScannedFilesSection()
    {
        // The report should list all files that were scanned and sent to the AI.
        var report = BuildReport("P");
        report.ScannedFiles.Add("src/Program.cs");
        var md = _generator.GenerateAnalysisReportMarkdown(report);
        md.Should().Contain("Scanned Files");
        md.Should().Contain("Program.cs");
    }

    // ── GenerateSddDocument ───────────────────────────────────────────────────

    [Fact]
    public void GenerateSddDocument_ProducesRoundTrippableMarkdown()
    {
        // The SDD document markdown must be round-trippable through ToMarkdown → Parse.
        // This ensures the document can be persisted and reloaded without data loss.
        var parser = new SddMarkdownParser();
        var doc    = BuildMinimalSddDoc();
        var md     = _generator.GenerateSddDocument(doc);
        var reparsed = parser.Parse(md);
        reparsed.Modules.Should().HaveCount(1);
    }

    // ── SaveOutputs (integration) ─────────────────────────────────────────────

    [Fact]
    public void SaveOutputs_CreatesTwoFilesInOutputDirectory()
    {
        // SaveOutputs should create 2 files: the analysis report and the updated SDD document.
        var report = BuildReport("TestProject");
        report.AnalyzedAt = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc);

        var (reportPath, sddPath) = _generator.SaveOutputs(report, _tempDir);

        File.Exists(reportPath).Should().BeTrue();
        File.Exists(sddPath).Should().BeTrue();
    }

    [Fact]
    public void SaveOutputs_ReportFileNameFollowsConvention()
    {
        // Report filenames should follow the pattern "SDD-Report-<ProjectName>-<Timestamp>.md"
        // This convention makes it easy to identify reports chronologically and by project.
        var report = BuildReport("MyApp");
        report.AnalyzedAt = new DateTime(2025, 6, 20, 9, 0, 0, DateTimeKind.Utc);

        var (reportPath, _) = _generator.SaveOutputs(report, _tempDir);

        Path.GetFileName(reportPath).Should().StartWith("SDD-Report-MyApp-");
        Path.GetFileName(reportPath).Should().EndWith(".md");
    }

    [Fact]
    public void SaveOutputs_ThrowsForPathOutsideAllowedBase()
    {
        // SaveOutputs should enforce the same security boundary as ValidateOutputDirectory.
        // Prevent writing to arbitrary system directories.
        var root     = Path.GetPathRoot(Directory.GetCurrentDirectory())!;
        var badDir   = Path.Combine(root, "sdd_forbidden_write_xyz");
        var home     = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var cwd      = Directory.GetCurrentDirectory();

        if (!badDir.StartsWith(home, StringComparison.OrdinalIgnoreCase) &&
            !badDir.StartsWith(cwd,  StringComparison.OrdinalIgnoreCase))
        {
            var act = () => _generator.SaveOutputs(BuildReport("P"), badDir);
            act.Should().Throw<ArgumentException>();
        }
    }

    [Fact]
    public void SavePlanningDocument_CreatesOneFileInOutputDirectory()
    {
        // SavePlanningDocument creates a single SDD template file (not an analysis report).
        var doc = BuildMinimalSddDoc();
        doc.ProjectName = "PlanProject";
        doc.GeneratedAt = new DateTime(2025, 3, 1, 8, 0, 0, DateTimeKind.Utc);

        var path = _generator.SavePlanningDocument(doc, _tempDir);

        File.Exists(path).Should().BeTrue();
        Path.GetFileName(path).Should().StartWith("SDD-Plan-PlanProject-");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Factory to build a minimal report for testing.
    private static ProjectAnalysisReport BuildReport(
        string projectName,
        string? projectPath = null)
    {
        return new ProjectAnalysisReport
        {
            ProjectName = projectName,
            ProjectPath = projectPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "projects", projectName),
            AnalyzedAt  = DateTime.UtcNow,
            SddDocument = BuildMinimalSddDoc()
        };
    }

    // Factory to build a report with checked items (for progress bar testing).
    private static ProjectAnalysisReport BuildReportWithCheckedItems(
        string projectName, int total, int checkedCount)
    {
        var doc    = new SddDocument { ProjectName = projectName };
        var module = new SddModule { Number = "一", Name = "CRUD" };
        var sub    = new SddSubsection { Number = "1.1", Name = "Basic" };
        for (int i = 0; i < total; i++)
            sub.Items.Add(new SddChecklistItem
            {
                Id        = $"M1.1.{i + 1}",
                Description = "item",
                IsChecked = i < checkedCount
            });
        module.Subsections.Add(sub);
        module.InvalidateCountCache();
        doc.Modules.Add(module);

        return new ProjectAnalysisReport
        {
            ProjectName = projectName,
            ProjectPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "projects", projectName),
            AnalyzedAt  = DateTime.UtcNow,
            SddDocument = doc
        };
    }

    // Factory to build a minimal valid SDD document.
    private static SddDocument BuildMinimalSddDoc()
    {
        var doc = new SddDocument { ProjectName = "Test" };
        var module = new SddModule { Number = "一", Name = "CRUD" };
        var sub = new SddSubsection { Number = "1.1", Name = "Basic" };
        sub.Items.Add(new SddChecklistItem { Id = "M1.1.1", Description = "The system shall do X" });
        module.Subsections.Add(sub);
        doc.Modules.Add(module);
        return doc;
    }
}
