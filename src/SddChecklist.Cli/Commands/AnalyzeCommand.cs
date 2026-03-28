using SddChecklist.Core.Services;
using SddChecklist.Core.Models;
using Spectre.Console;

namespace SddChecklist.Cli.Commands;

public static class AnalyzeCommand
{
    public static async Task<int> ExecuteAsync(
        string projectPath,
        string? token,
        string? output,
        CancellationToken ct)
    {
        AnsiConsole.Write(new FigletText("SDD Analyzer").Color(Color.Cyan1));
        AnsiConsole.MarkupLine("[grey]Spec-Driven Development — Project Analysis Mode[/]");
        AnsiConsole.WriteLine();

        // Resolve path
        var resolvedPath = Path.GetFullPath(projectPath);
        if (!Directory.Exists(resolvedPath))
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] Directory not found: {resolvedPath}");
            return 1;
        }

        // Resolve GitHub token (CLI flag → .env → prompt)
        var githubToken = token ?? DotenvLoader.GetToken();

        if (string.IsNullOrEmpty(githubToken))
        {
            githubToken = AnsiConsole.Prompt(
                new TextPrompt<string>("[yellow]GitHub Token[/] (for GitHub Copilot AI):")
                    .Secret());
        }

        var outputDir = output ?? DotenvLoader.GetOutputDir() ?? resolvedPath;

        AnsiConsole.MarkupLine($"[cyan]Project:[/] {resolvedPath}");
        AnsiConsole.MarkupLine($"[cyan]Output:[/] {outputDir}");
        AnsiConsole.WriteLine();

        try
        {
            var model = DotenvLoader.GetModel("gpt-4o");
            var ai = new GitHubCopilotService(githubToken, model);
            var analyzer = new ProjectAnalyzerService(ai);
            var generator = new ReportGenerator();

            ProjectAnalysisReport? report = null;

            await AnsiConsole.Progress()
                .Columns(
                    new TaskDescriptionColumn(),
                    new ProgressBarColumn(),
                    new PercentageColumn(),
                    new SpinnerColumn())
                .StartAsync(async ctx =>
                {
                    var mainTask = ctx.AddTask("[cyan]Analyzing project...[/]", maxValue: 100);

                    var progress = new Progress<(string message, int percent)>(update =>
                    {
                        mainTask.Description = $"[cyan]{update.message}[/]";
                        mainTask.Value = update.percent;
                    });

                    report = await analyzer.AnalyzeAsync(resolvedPath, progress, ct);
                });

            AnsiConsole.WriteLine();

            // Display results summary
            AnsiConsole.Write(new Rule("[bold green]Analysis Complete[/]").RuleStyle("green"));
            AnsiConsole.WriteLine();

            // Coverage panel
            var covered = report!.TotalChecked;
            var total = report.TotalItems;
            var pct = report.CoveragePercentage;

            var coverageColor = pct >= 70 ? "green" : pct >= 40 ? "yellow" : "red";
            AnsiConsole.Write(new Panel(
                $"[bold {coverageColor}]{pct:F1}%[/] SDD Coverage\n" +
                $"[dim]{covered} of {total} requirements implemented[/]")
                .Header("[bold]Coverage Summary[/]")
                .Border(BoxBorder.Rounded)
                .BorderColor(pct >= 70 ? Color.Green : pct >= 40 ? Color.Yellow : Color.Red)
                .Padding(2, 1));

            AnsiConsole.WriteLine();

            // Technologies
            if (report.DetectedTechnologies.Count > 0)
            {
                AnsiConsole.MarkupLine("[cyan]Detected Technologies:[/] " +
                    string.Join(", ", report.DetectedTechnologies.Select(t => $"[bold]{t}[/]")));
                AnsiConsole.WriteLine();
            }

            // Module table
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
                    >= 80 => ("green", "✅ Good"),
                    >= 50 => ("yellow", "⚠️  Partial"),
                    >= 20 => ("orange1", "🔶 Low"),
                    _ => ("red", "❌ Missing")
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

            // Overall pros/cons
            if (report.OverallPros.Count > 0 || report.OverallCons.Count > 0)
            {
                var columns = new Columns(
                    new Panel(
                        string.Join("\n", report.OverallPros.Select(p => $"✅ {p}")))
                        .Header("[green]Strengths[/]")
                        .Border(BoxBorder.Rounded)
                        .BorderColor(Color.Green),
                    new Panel(
                        string.Join("\n", report.OverallCons.Select(c => $"❌ {c}")))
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
                    AnsiConsole.MarkupLine($"  [yellow]{i + 1}.[/] {Markup.Escape(report.OverallSuggestions[i])}");
                AnsiConsole.WriteLine();
            }

            // Save outputs
            AnsiConsole.Write(new Rule("[bold]Saving Outputs[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            var (reportPath, sddPath) = generator.SaveOutputs(report, outputDir);

            AnsiConsole.MarkupLine($"[green]✓[/] SDD Report:   [link]{reportPath}[/]");
            AnsiConsole.MarkupLine($"[green]✓[/] SDD Document: [link]{sddPath}[/]");
            AnsiConsole.WriteLine();

            // M5.1.3: Auto-commit after analysis (counts as 1 iteration)
            var gitService = new GitAutoCommitService(resolvedPath);
            if (gitService.IsGitRepo())
            {
                var summary = $"SDD analysis: {report.CoveragePercentage:F1}% coverage ({report.TotalChecked}/{report.TotalItems} items)";
                var committed = await gitService.RecordIterationAsync(summary, ct);
                if (committed)
                    AnsiConsole.MarkupLine("[dim]Auto-committed SDD outputs to git (M5.1.3)[/]");
            }

            AnsiConsole.MarkupLine("[bold green]Analysis complete![/] Review the report and SDD document for detailed findings.");

            return 0;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("\n[yellow]Cancelled.[/]");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {Markup.Escape(ex.Message)}");
            AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
            return 1;
        }
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..(max - 1)] + "…";
}
