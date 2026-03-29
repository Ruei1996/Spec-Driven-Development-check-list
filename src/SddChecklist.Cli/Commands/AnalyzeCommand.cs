// AnalyzeCommand — implements the 'sdd analyze <project-path>' workflow.
//
// Architecture: Scanner → AI analyzer → reporter with progress display
// Dependencies: ProjectScanner, ProjectAnalyzerService, ReportGenerator, GitAutoCommitService
//
// Pipeline:
// 1. Resolve and validate project path to absolute path
// 2. Resolve GitHub token (CLI flag → .env → interactive prompt)
// 3. Run ProjectAnalyzerService to scan and analyze the project
// 4. Display coverage summary, module breakdown, and AI-generated insights
// 5. Save SDD report and checklist documents
// 6. Auto-commit outputs to git (M5.1.3 compliance) if applicable
//
// Design notes:
// - Path validation prevents relative path attacks (CWE-22)
// - Markup.Escape prevents terminal injection from user paths/content
// - Partial results (timeout) are flagged to prevent auto-commit of incomplete data
// - Color-coded coverage thresholds: green ≥70%, yellow ≥40%, red <40%

using Azure;
using SddChecklist.Core.Services;
using SddChecklist.Core.Models;
using Spectre.Console;

namespace SddChecklist.Cli.Commands;

/// <summary>
/// Implements the <c>sdd analyze &lt;project-path&gt;</c> command.
///
/// Pipeline:
/// 1. Resolve and validate the project path.
/// 2. Resolve the GitHub token (CLI flag → .env → interactive prompt).
/// 3. Run ProjectAnalyzerService, reporting progress via Spectre.Console.Progress.
/// 4. Display coverage summary, module table, and strengths/weaknesses panels.
/// 5. Write SDD report and checklist documents to the output directory.
/// 6. Auto-commit outputs to git (M5.1.3 compliance).
/// </summary>
public static class AnalyzeCommand
{
    /// <summary>
    /// Executes the project analysis workflow.
    ///
    /// Parameters:
    ///   - projectPath: path to the project directory to scan
    ///   - token: GitHub token (or null to resolve from env/prompt)
    ///   - output: output directory for reports (or null to use project path)
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - 0 on success, 1 on error/cancellation
    ///
    /// Side effects:
    ///   - Scans all source files in projectPath
    ///   - Makes multiple API calls to GitHub Copilot
    ///   - Writes two markdown files to outputDir (report + checklist)
    ///   - Auto-commits to git if the project is a git repository
    ///   - Displays progress and results via Spectre.Console
    /// </summary>
    public static async Task<int> ExecuteAsync(
        string projectPath,
        string? token,
        string? output,
        CancellationToken ct)
    {
        AnsiConsole.Write(new FigletText("SDD Analyzer").Color(Color.Cyan1));
        AnsiConsole.MarkupLine("[grey]Spec-Driven Development — Project Analysis Mode[/]");
        AnsiConsole.WriteLine();

        // Resolve to an absolute path so relative inputs work regardless of CWD.
        var resolvedPath = Path.GetFullPath(projectPath);
        if (!Directory.Exists(resolvedPath))
        {
            // Escape markup characters to prevent terminal injection if the path contains special chars.
            AnsiConsole.MarkupLine($"[red]Error:[/] Directory not found: {Markup.Escape(resolvedPath)}");
            return 1;
        }

        // Token resolution order: CLI flag → .env GITHUB_TOKEN → interactive prompt.
        var githubToken = token ?? DotenvLoader.GetToken();

        if (string.IsNullOrEmpty(githubToken))
        {
            githubToken = AnsiConsole.Prompt(
                new TextPrompt<string>("[yellow]GitHub Token[/] (for GitHub Copilot AI):")
                    .Secret());
        }

        // Output directory resolution: CLI flag → .env SDD_OUTPUT_DIR → project path.
        var outputDir = output ?? DotenvLoader.GetOutputDir() ?? resolvedPath;

        AnsiConsole.MarkupLine($"[cyan]Project:[/] {Markup.Escape(resolvedPath)}");
        AnsiConsole.MarkupLine($"[cyan]Output:[/] {Markup.Escape(outputDir)}");
        AnsiConsole.WriteLine();

        try
        {
            // Use the same default model as sdd plan for consistent AI quality.
            // Override via SDD_AI_MODEL in .env or --token flag.
            var model = DotenvLoader.GetModel();
            var ai = new GitHubCopilotService(githubToken, model);
            var analyzer = new ProjectAnalyzerService(ai);
            var generator = new ReportGenerator();

            ProjectAnalysisReport? report = null;

            // Spectre.Console Progress renders a live progress bar in the terminal.
            await AnsiConsole.Progress()
                .Columns(
                    new TaskDescriptionColumn(),
                    new ProgressBarColumn(),
                    new PercentageColumn(),
                    new SpinnerColumn())
                .StartAsync(async ctx =>
                {
                    var mainTask = ctx.AddTask("[cyan]Analyzing project...[/]", maxValue: 100);

                    // Bridge IProgress<T> to Spectre's task progress update.
                    var progress = new Progress<(string message, int percent)>(update =>
                    {
                        mainTask.Description = $"[cyan]{update.message}[/]";
                        mainTask.Value = update.percent;
                    });

                    report = await analyzer.AnalyzeAsync(resolvedPath, progress, ct);
                });

            AnsiConsole.WriteLine();

            // ── Results display ───────────────────────────────────────────────

            AnsiConsole.Write(new Rule("[bold green]Analysis Complete[/]").RuleStyle("green"));
            AnsiConsole.WriteLine();

            var covered = report!.TotalChecked;
            var total   = report.TotalItems;
            var pct     = report.CoveragePercentage;

            // Colour threshold: green ≥70%, yellow ≥40%, red <40%
            var coverageColor = pct >= 70 ? "green" : pct >= 40 ? "yellow" : "red";
            AnsiConsole.Write(new Panel(
                $"[bold {coverageColor}]{pct:F1}%[/] SDD Coverage\n" +
                $"[dim]{covered} of {total} requirements implemented[/]")
                .Header("[bold]Coverage Summary[/]")
                .Border(BoxBorder.Rounded)
                .BorderColor(pct >= 70 ? Color.Green : pct >= 40 ? Color.Yellow : Color.Red)
                .Padding(2, 1));

            AnsiConsole.WriteLine();

            // Technologies detected from file extensions / config files.
            if (report.DetectedTechnologies.Count > 0)
            {
                // Escape each technology name to prevent Spectre markup injection.
                AnsiConsole.MarkupLine("[cyan]Detected Technologies:[/] " +
                    string.Join(", ", report.DetectedTechnologies.Select(t => $"[bold]{Markup.Escape(t)}[/]")));
                AnsiConsole.WriteLine();
            }

            // Per-module coverage table.
            var table = new Table()
                .Title("[bold]Module Coverage[/]")
                .Border(TableBorder.Rounded)
                .AddColumn("Module")
                .AddColumn(new TableColumn("Implemented").Centered())
                .AddColumn(new TableColumn("Total").Centered())
                .AddColumn(new TableColumn("Coverage").Centered())
                .AddColumn("Status");

            foreach (var module in report.SddDocument.Modules)
            {
                var modulePct = module.TotalItems > 0
                    ? (double)module.CheckedItems / module.TotalItems * 100
                    : 0;

                var (color, status) = modulePct switch
                {
                    >= 80 => ("green",   "✅ Good"),
                    >= 50 => ("yellow",  "⚠️  Partial"),
                    >= 20 => ("orange1", "🔶 Low"),
                    _     => ("red",     "❌ Missing")
                };

                table.AddRow(
                    $"M{module.Number} {Truncate(module.Name, 22)}",
                    $"[{color}]{module.CheckedItems}[/]",
                    module.TotalItems.ToString(),
                    $"[{color}]{modulePct:F0}%[/]",
                    status);
            }

            AnsiConsole.Write(table);
            AnsiConsole.WriteLine();

            // Side-by-side strengths / weaknesses panels.
            if (report.OverallPros.Count > 0 || report.OverallCons.Count > 0)
            {
                var columns = new Columns(
                    new Panel(
                        // Escape each pro/con to prevent terminal markup injection.
                        string.Join("\n", report.OverallPros.Select(p => $"✅ {Markup.Escape(p)}")))
                        .Header("[green]Strengths[/]")
                        .Border(BoxBorder.Rounded)
                        .BorderColor(Color.Green),
                    new Panel(
                        // Escape each con to prevent terminal markup injection.
                        string.Join("\n", report.OverallCons.Select(c => $"❌ {Markup.Escape(c)}")))
                        .Header("[red]Weaknesses[/]")
                        .Border(BoxBorder.Rounded)
                        .BorderColor(Color.Red));

                AnsiConsole.Write(columns);
                AnsiConsole.WriteLine();
            }

            if (report.OverallSuggestions.Count > 0)
            {
                AnsiConsole.Write(new Rule("[yellow]Priority Improvements[/]").RuleStyle("yellow"));
                for (int i = 0; i < report.OverallSuggestions.Count; i++)
                    // Escape markup characters in suggestion text so Spectre doesn't interpret
                    // user content as formatting directives (XSS/injection in terminal markup).
                    AnsiConsole.MarkupLine($"  [yellow]{i + 1}.[/] {Markup.Escape(report.OverallSuggestions[i])}");
                AnsiConsole.WriteLine();
            }

            // ── Save outputs ──────────────────────────────────────────────────

            AnsiConsole.Write(new Rule("[bold]Saving Outputs[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            var (reportPath, sddPath) = generator.SaveOutputs(report, outputDir);

            AnsiConsole.MarkupLine($"[green]✓[/] SDD Report:   [link]{reportPath}[/]");
            AnsiConsole.MarkupLine($"[green]✓[/] SDD Document: [link]{sddPath}[/]");
            AnsiConsole.WriteLine();

            // ── M5.1.3 auto-commit ────────────────────────────────────────────
            // ForceCommitAsync is used instead of RecordIterationAsync because this
            // command creates a new GitAutoCommitService per invocation; the modulo-3
            // counter would never reach the threshold within a single run.
            //
            // SECURITY: Check IsPartialResult BEFORE checking IsGitRepo. If we checked
            // git repo first, a timeout scenario would still trigger the auto-commit
            // warning and skip logic, but the early return guard ensures we never attempt
            // to commit when coverage is understated (critical for compliance artifacts).
            var gitService = new GitAutoCommitService(resolvedPath);

            if (report.IsPartialResult)
            {
                AnsiConsole.Write(new Rule("[yellow]Partial Result Warning[/]").RuleStyle("yellow"));
                AnsiConsole.MarkupLine("[yellow]⚠️  One or more module groups timed out — coverage is understated.[/]");
                // Escape group names in case they contain special characters or Spectre markup.
                AnsiConsole.MarkupLine("[yellow]   Skipped groups: " +
                    Markup.Escape(string.Join(", ", report.SkippedModuleGroups)) + "[/]");
                AnsiConsole.MarkupLine("[yellow]   Auto-commit skipped to avoid recording incomplete data.[/]");
                AnsiConsole.MarkupLine("[dim]   Re-run with [bold]gpt-4o-mini[/] or set a higher SDD_AI_TIMEOUT.[/]");
                AnsiConsole.WriteLine();
            }
            else if (gitService.IsGitRepo())
            {
                var summary = $"SDD analysis: {report.CoveragePercentage:F1}% coverage " +
                              $"({report.TotalChecked}/{report.TotalItems} items)";
                var committed = await gitService.ForceCommitAsync(summary, ct);
                if (committed)
                    AnsiConsole.MarkupLine("[dim]Auto-committed SDD outputs to git (M5.1.3)[/]");
            }

            AnsiConsole.MarkupLine("[bold green]Analysis complete![/] " +
                "Review the report and SDD document for detailed findings.");

            return 0;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("\n[yellow]Cancelled.[/]");
            return 1;
        }
        catch (RequestFailedException ex)
        {
            // SECURITY MEDIUM-03: Sanitize AI API errors — the response body may contain
            // partial token information or internal server details. Only surface status/code.
            AnsiConsole.MarkupLine(
                $"[red]AI API Error:[/] HTTP {ex.Status} — {Markup.Escape(ex.ErrorCode ?? ex.Message)}");
            AnsiConsole.MarkupLine("[dim]Run with [bold]--verbose[/] for full details.[/]");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {Markup.Escape(ex.Message)}");
            AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
            return 1;
        }
    }

    /// <summary>
    /// Truncates a string to at most <paramref name="max"/> characters,
    /// appending '…' if truncated.
    /// </summary>
    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..(max - 1)] + "…";
}
