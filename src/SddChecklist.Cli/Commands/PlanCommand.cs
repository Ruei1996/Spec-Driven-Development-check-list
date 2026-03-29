// PlanCommand — implements the interactive 'sdd plan' wizard for project specification.
//
// Architecture: 5-step state machine with Spectre.Console UI
// Dependencies: GitHubCopilotService, SddMarkdownParser, ReportGenerator
//
// Workflow:
// 1. Prompt for project metadata (name, description, type)
// 2. Multi-select relevant SDD modules from the template
// 3. AI-guided discussion loop (up to 3 rounds of targeted questions)
// 4. AI generates a customized SDD checklist based on the discussion context
// 5. Display results and optionally save to disk
//
// Design notes:
// - Planning notes are accumulated in a StringBuilder to give the final AI call
//   full conversation context for accurate item checking
// - MaxDiscussionRounds is capped at 3 to balance UX (avoid fatigue) with quality
// - Token-budgeting strategy: most context fits within GitHub Models free tier limit

using Azure;
using SddChecklist.Core.Services;
using SddChecklist.Core.Models;
using Spectre.Console;

namespace SddChecklist.Cli.Commands;

/// <summary>
/// Implements the <c>sdd plan</c> command.
///
/// Interactive five-step wizard:
/// 1. Collect project name, description, and type from the user.
/// 2. Let the user pick which SDD modules are relevant to their project.
/// 3. Run 1–3 rounds of AI-guided requirements discussion via ChatAsync.
/// 4. Ask the AI to generate a customised SDD checklist via GenerateSddFromPlanningSession.
/// 5. Optionally save the resulting SDD document to disk.
/// </summary>
public static class PlanCommand
{
    // Capped at 3 rounds because more rounds:
    // - Increase total token usage (each round consumes ~500 tokens for ChatAsync + history)
    // - Cause user fatigue (longer interaction time before seeing results)
    // - Diminish returns (most key requirements are captured after 2 rounds)
    // 3 rounds balances UX: enough context without fatigue.
    private const int MaxDiscussionRounds = 3;

    /// <summary>
    /// Executes the interactive plan workflow.
    ///
    /// Parameters:
    ///   - token: GitHub token (or null to resolve from env/prompt)
    ///   - output: output directory (or null to use CWD)
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - 0 on success, 1 on error/cancellation
    ///
    /// Side effects:
    ///   - Prompts user for input via Spectre.Console
    ///   - Calls GitHub Copilot API multiple times
    ///   - Optionally writes SDD document to disk
    /// </summary>
    public static async Task<int> ExecuteAsync(string? token, string? output, CancellationToken ct)
    {
        AnsiConsole.Write(new FigletText("SDD Planner").Color(Color.Blue));
        AnsiConsole.MarkupLine("[grey]Spec-Driven Development — Interactive Planning Mode[/]");
        AnsiConsole.WriteLine();

        // Token resolution order: CLI flag → .env GITHUB_TOKEN → interactive prompt.
        var githubToken = token ?? DotenvLoader.GetToken();

        if (string.IsNullOrEmpty(githubToken))
        {
            githubToken = AnsiConsole.Prompt(
                new TextPrompt<string>("[yellow]GitHub Token[/] (for GitHub Copilot AI):")
                    .Secret());
        }

        // Default output: CLI flag → .env SDD_OUTPUT_DIR → current working directory.
        var outputDir = output ?? DotenvLoader.GetOutputDir() ?? Directory.GetCurrentDirectory();

        try
        {
            var model     = DotenvLoader.GetModel();
            var ai        = new GitHubCopilotService(githubToken, model);
            var parser    = new SddMarkdownParser();
            var generator = new ReportGenerator();

            // Load the full SDD template from the embedded resource.
            var templateDoc = parser.ParseFromEmbeddedResource();

            AnsiConsole.MarkupLine("[green]✓[/] Connected to GitHub Copilot AI");
            AnsiConsole.MarkupLine($"[green]✓[/] Loaded SDD Checklist: " +
                $"[bold]{templateDoc.TotalItems} items[/] across [bold]{templateDoc.Modules.Count} modules[/]");
            AnsiConsole.WriteLine();

            // ── Step 1: Project information ───────────────────────────────────

            AnsiConsole.Write(new Rule("[yellow]Step 1: Project Information[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            var projectName = AnsiConsole.Prompt(
                new TextPrompt<string>("[cyan]Project name:[/]")
                    .Validate(n => n.Length >= 2
                        ? ValidationResult.Success()
                        : ValidationResult.Error("Name must be at least 2 characters")));

            var projectDescription = AnsiConsole.Prompt(
                new TextPrompt<string>("[cyan]Briefly describe your project:[/]")
                    .Validate(d => d.Length >= 10
                        ? ValidationResult.Success()
                        : ValidationResult.Error("Please provide at least 10 characters")));

            var projectType = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[cyan]Project type:[/]")
                    .AddChoices(
                        "Web Application (Full-stack)",
                        "REST API / Backend Service",
                        "Mobile App",
                        "Desktop Application",
                        "CLI Tool",
                        "Microservices",
                        "Other"));

            AnsiConsole.WriteLine();

            // ── Step 2: Module selection ──────────────────────────────────────

            AnsiConsole.Write(new Rule("[yellow]Step 2: Select Relevant Modules[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            AnsiConsole.MarkupLine("[grey]Available modules (select all that apply to your project):[/]");
            AnsiConsole.WriteLine();

            // Build a label→module dictionary so that the reverse lookup after selection
            // is O(1) and robust to label format changes (avoids fragile IndexOf).
            // Previous code used templateDoc.Modules.FindIndex(m => ...) which is O(n)
            // and breaks if the label format changes (e.g. adding/removing spacing).
            var moduleLabelMap = templateDoc.Modules.ToDictionary(
                m => $"M{m.Number} — {m.Name} ({m.TotalItems} requirements)",
                m => m);

            var selectedModuleLabels = AnsiConsole.Prompt(
                new MultiSelectionPrompt<string>()
                    .Title("[cyan]Which modules apply to your project?[/]")
                    .PageSize(20)
                    .InstructionsText("[grey](Space to select, Enter to confirm)[/]")
                    .AddChoices(moduleLabelMap.Keys));

            // Look up each selected label in the dictionary to get the SddModule object.
            var selectedModules = selectedModuleLabels
                .Select(label => moduleLabelMap[label])
                .ToList();

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine($"[green]✓[/] Selected {selectedModules.Count} modules");
            AnsiConsole.WriteLine();

            // ── Step 3: AI-guided requirements discussion ─────────────────────

            AnsiConsole.Write(new Rule("[yellow]Step 3: AI-Guided Requirements Discussion[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            // Prime the AI with project context so it can ask targeted questions.
            ai.AddSystemMessage($"""
                You are an expert software architect helping plan a Spec-Driven Development (SDD) checklist.
                The project is: "{projectName}" - {projectDescription} ({projectType})

                Your role:
                1. Ask targeted questions to understand the project's scale, requirements, and constraints.
                2. Help the user think through which SDD requirements are genuinely needed.
                3. Be concise and practical — avoid unnecessary complexity for small projects.
                4. After gathering enough information, summarize the key requirements.
                """);

            var selectedModulesInfo = string.Join(", ",
                selectedModules.Select(m => $"M{m.Number} {m.Name}"));

            AnsiConsole.MarkupLine("[dim]Starting conversation with GitHub Copilot AI...[/]");
            AnsiConsole.WriteLine();

            // Accumulate the planning session in StringBuilder so the final AI call
            // (GenerateSddFromPlanningSession) has the full context of the discussion.
            // This is necessary because the final call needs to see all user answers
            // to the AI's questions in order to generate accurate item checks.
            var planningNotes = new System.Text.StringBuilder();
            planningNotes.AppendLine($"Project: {projectName}");
            planningNotes.AppendLine($"Description: {projectDescription}");
            planningNotes.AppendLine($"Type: {projectType}");
            planningNotes.AppendLine($"Selected Modules: {selectedModulesInfo}");
            planningNotes.AppendLine();

            // Initial AI turn: ask it to generate 3–5 targeted questions.
            string aiResponse = string.Empty;
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("[cyan]AI is thinking...[/]", async ctx =>
                {
                    aiResponse = await ai.ChatAsync(
                        $"I'm planning a project: \"{projectName}\" - {projectDescription} ({projectType}). " +
                        $"I've selected these SDD modules as relevant: {selectedModulesInfo}. " +
                        "Please ask me 3-5 targeted questions to better understand my requirements, " +
                        "scale, and constraints. Be concise.", ct);
                });

            AnsiConsole.MarkupLine("[bold cyan]AI Assistant:[/]");
            AnsiConsole.Write(new Panel(aiResponse).Border(BoxBorder.Rounded).BorderColor(Color.Blue));
            AnsiConsole.WriteLine();

            planningNotes.AppendLine($"AI Questions:\n{aiResponse}\n");

            // Conversation loop: up to MaxDiscussionRounds user reply rounds.
            for (int round = 0; round < MaxDiscussionRounds; round++)
            {
                var userInput = AnsiConsole.Prompt(
                    new TextPrompt<string>("[bold green]Your answer[/] (or [grey]'done'[/] to finish):")
                        .AllowEmpty());

                // Allow the user to exit the loop early.
                if (string.IsNullOrWhiteSpace(userInput) ||
                    userInput.Equals("done", StringComparison.OrdinalIgnoreCase))
                    break;

                planningNotes.AppendLine($"User: {userInput}");
                AnsiConsole.WriteLine();

                await AnsiConsole.Status()
                    .Spinner(Spinner.Known.Dots)
                    .StartAsync("[cyan]AI is thinking...[/]", async ctx =>
                    {
                        aiResponse = await ai.ChatAsync(userInput, ct);
                    });

                AnsiConsole.MarkupLine("[bold cyan]AI Assistant:[/]");
                AnsiConsole.Write(new Panel(aiResponse).Border(BoxBorder.Rounded).BorderColor(Color.Blue));
                AnsiConsole.WriteLine();

                planningNotes.AppendLine($"AI: {aiResponse}\n");

                // On the final round, ask the AI to produce a concise requirements summary.
                if (round == MaxDiscussionRounds - 1)
                {
                    await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Dots)
                        .StartAsync("[cyan]Generating requirements summary...[/]", async ctx =>
                        {
                            aiResponse = await ai.ChatAsync(
                                "Based on our discussion, please summarize the key requirements " +
                                "in 5-8 bullet points.", ct);
                        });

                    AnsiConsole.MarkupLine("[bold cyan]Requirements Summary:[/]");
                    AnsiConsole.Write(new Panel(aiResponse).Border(BoxBorder.Rounded).BorderColor(Color.Green));
                    AnsiConsole.WriteLine();
                    planningNotes.AppendLine($"Summary:\n{aiResponse}");
                }
            }

            // ── Step 4: Generate SDD Document ─────────────────────────────────

            AnsiConsole.Write(new Rule("[yellow]Step 4: Generating SDD Document[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            SddDocument? sddDoc = null;
            await AnsiConsole.Progress()
                .StartAsync(async ctx =>
                {
                    var task = ctx.AddTask(
                        "[cyan]Analyzing requirements and generating SDD checklist...[/]");
                    task.MaxValue = 100;
                    task.Value = 10;

                    // One-shot AI call: planning notes → JSON array of checked item IDs.
                    // Pass the full conversation history so the AI can make informed decisions
                    // about which items are relevant based on all the context gathered.
                    sddDoc = await ai.GenerateSddFromPlanningSession(
                        projectName, projectDescription, planningNotes.ToString(), templateDoc, ct);

                    task.Value = 100;
                });

            AnsiConsole.MarkupLine(
                $"[green]✓[/] Generated SDD with [bold]{sddDoc!.CheckedItems}[/] checked items " +
                $"([bold]{sddDoc.CompletionPercentage}%[/] of full checklist)");
            AnsiConsole.WriteLine();

            // Summary table: only show modules that have at least one checked item.
            var table = new Table()
                .Border(TableBorder.Rounded)
                .AddColumn("Module")
                .AddColumn(new TableColumn("Required").Centered())
                .AddColumn(new TableColumn("Total").Centered())
                .AddColumn(new TableColumn("Coverage").Centered());

            foreach (var module in sddDoc.Modules.Where(m => m.CheckedItems > 0))
            {
                var pct   = (double)module.CheckedItems / module.TotalItems * 100;
                var color = pct >= 70 ? "green" : pct >= 30 ? "yellow" : "red";
                table.AddRow(
                    $"M{module.Number} {module.Name}",
                    $"[{color}]{module.CheckedItems}[/]",
                    module.TotalItems.ToString(),
                    $"[{color}]{pct:F0}%[/]");
            }

            AnsiConsole.Write(table);
            AnsiConsole.WriteLine();

            // ── Step 5: Review and save ───────────────────────────────────────

            AnsiConsole.Write(new Rule("[yellow]Step 5: Review & Save[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            var confirmed = AnsiConsole.Confirm(
                $"[cyan]Save this SDD document to:[/] [grey]{outputDir}[/]?");

            if (confirmed)
            {
                var savedPath = generator.SavePlanningDocument(sddDoc, outputDir);
                AnsiConsole.MarkupLine($"[green]✓ Saved:[/] [link]{savedPath}[/]");
                AnsiConsole.WriteLine();
                AnsiConsole.MarkupLine("[bold green]Planning complete![/] " +
                    "Review the SDD document, then use it as your development guide.");
                AnsiConsole.MarkupLine("[dim]Tip: Run [bold]sdd analyze <project-path>[/] " +
                    "after implementation to check your coverage.[/]");
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("\n[yellow]Cancelled.[/]");
            return 1;
        }
        catch (RequestFailedException ex)
        {
            // SECURITY MEDIUM-03: Sanitize AI API errors to avoid leaking token info.
            AnsiConsole.MarkupLine(
                $"[red]AI API Error:[/] HTTP {ex.Status} — {Markup.Escape(ex.ErrorCode ?? ex.Message)}");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
            return 1;
        }
    }
}
