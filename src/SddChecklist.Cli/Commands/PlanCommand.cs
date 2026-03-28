using SddChecklist.Core.Services;
using SddChecklist.Core.Models;
using Spectre.Console;

namespace SddChecklist.Cli.Commands;

public static class PlanCommand
{
    public static async Task<int> ExecuteAsync(string? token, string? output, CancellationToken ct)
    {
        AnsiConsole.Write(new FigletText("SDD Planner").Color(Color.Blue));
        AnsiConsole.MarkupLine("[grey]Spec-Driven Development — Interactive Planning Mode[/]");
        AnsiConsole.WriteLine();

        // Resolve GitHub token (CLI flag → .env → prompt)
        var githubToken = token ?? DotenvLoader.GetToken();

        if (string.IsNullOrEmpty(githubToken))
        {
            githubToken = AnsiConsole.Prompt(
                new TextPrompt<string>("[yellow]GitHub Token[/] (for GitHub Copilot AI):")
                    .Secret());
        }

        var outputDir = output ?? DotenvLoader.GetOutputDir() ?? Directory.GetCurrentDirectory();

        try
        {
            var model = DotenvLoader.GetModel();
            var ai = new GitHubCopilotService(githubToken, model);
            var parser = new SddMarkdownParser();
            var generator = new ReportGenerator();

            var templateDoc = parser.ParseFromEmbeddedResource();

            AnsiConsole.MarkupLine("[green]✓[/] Connected to GitHub Copilot AI");
            AnsiConsole.MarkupLine($"[green]✓[/] Loaded SDD Checklist: [bold]{templateDoc.TotalItems} items[/] across [bold]{templateDoc.Modules.Count} modules[/]");
            AnsiConsole.WriteLine();

            // Step 1: Project info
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

            // Step 2: Module selection
            AnsiConsole.Write(new Rule("[yellow]Step 2: Select Relevant Modules[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            AnsiConsole.MarkupLine("[grey]Available modules (select all that apply to your project):[/]");
            AnsiConsole.WriteLine();

            var moduleChoices = templateDoc.Modules
                .Select(m => $"M{m.Number} — {m.Name} ({m.TotalItems} requirements)")
                .ToList();

            var selectedModuleLabels = AnsiConsole.Prompt(
                new MultiSelectionPrompt<string>()
                    .Title("[cyan]Which modules apply to your project?[/]")
                    .PageSize(20)
                    .InstructionsText("[grey](Space to select, Enter to confirm)[/]")
                    .AddChoices(moduleChoices));

            var selectedModuleNumbers = selectedModuleLabels
                .Select(label => templateDoc.Modules[moduleChoices.IndexOf(label)])
                .ToList();

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine($"[green]✓[/] Selected {selectedModuleNumbers.Count} modules");
            AnsiConsole.WriteLine();

            // Step 3: AI-guided planning discussion
            AnsiConsole.Write(new Rule("[yellow]Step 3: AI-Guided Requirements Discussion[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            ai.AddSystemMessage($"""
                You are an expert software architect helping plan a Spec-Driven Development (SDD) checklist.
                The project is: "{projectName}" - {projectDescription} ({projectType})

                Your role:
                1. Ask targeted questions to understand the project's scale, requirements, and constraints.
                2. Help the user think through which SDD requirements are genuinely needed.
                3. Be concise and practical — avoid unnecessary complexity for small projects.
                4. After gathering enough information, summarize the key requirements.
                """);

            var selectedModulesInfo = string.Join(", ", selectedModuleNumbers.Select(m => $"M{m.Number} {m.Name}"));

            AnsiConsole.MarkupLine("[dim]Starting conversation with GitHub Copilot AI...[/]");
            AnsiConsole.WriteLine();

            var planningNotes = new System.Text.StringBuilder();
            planningNotes.AppendLine($"Project: {projectName}");
            planningNotes.AppendLine($"Description: {projectDescription}");
            planningNotes.AppendLine($"Type: {projectType}");
            planningNotes.AppendLine($"Selected Modules: {selectedModulesInfo}");
            planningNotes.AppendLine();

            // Initial AI message
            string aiResponse = string.Empty;
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("[cyan]AI is thinking...[/]", async ctx =>
                {
                    aiResponse = await ai.ChatAsync(
                        $"I'm planning a project: \"{projectName}\" - {projectDescription} ({projectType}). " +
                        $"I've selected these SDD modules as relevant: {selectedModulesInfo}. " +
                        "Please ask me 3-5 targeted questions to better understand my requirements, scale, and constraints. " +
                        "Be concise.", ct);
                });

            AnsiConsole.MarkupLine("[bold cyan]AI Assistant:[/]");
            var aiPanel = new Panel(aiResponse)
                .Border(BoxBorder.Rounded)
                .BorderColor(Color.Blue);
            AnsiConsole.Write(aiPanel);
            AnsiConsole.WriteLine();

            planningNotes.AppendLine($"AI Questions:\n{aiResponse}\n");

            // Conversation loop (2-3 rounds)
            for (int round = 0; round < 3; round++)
            {
                var userInput = AnsiConsole.Prompt(
                    new TextPrompt<string>("[bold green]Your answer[/] (or [grey]'done'[/] to finish):")
                        .AllowEmpty());

                if (string.IsNullOrWhiteSpace(userInput) || userInput.Equals("done", StringComparison.OrdinalIgnoreCase))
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

                // On last round, ask AI to summarize
                if (round == 2)
                {
                    await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Dots)
                        .StartAsync("[cyan]Generating requirements summary...[/]", async ctx =>
                        {
                            aiResponse = await ai.ChatAsync(
                                "Based on our discussion, please summarize the key requirements in 5-8 bullet points.", ct);
                        });

                    AnsiConsole.MarkupLine("[bold cyan]Requirements Summary:[/]");
                    AnsiConsole.Write(new Panel(aiResponse).Border(BoxBorder.Rounded).BorderColor(Color.Green));
                    AnsiConsole.WriteLine();
                    planningNotes.AppendLine($"Summary:\n{aiResponse}");
                }
            }

            // Step 4: Generate SDD Document
            AnsiConsole.Write(new Rule("[yellow]Step 4: Generating SDD Document[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            SddDocument? sddDoc = null;
            await AnsiConsole.Progress()
                .StartAsync(async ctx =>
                {
                    var task = ctx.AddTask("[cyan]Analyzing requirements and generating SDD checklist...[/]");
                    task.MaxValue = 100;
                    task.Value = 10;

                    sddDoc = await ai.GenerateSddFromPlanningSession(
                        projectName,
                        projectDescription,
                        planningNotes.ToString(),
                        templateDoc,
                        ct);

                    task.Value = 100;
                });

            AnsiConsole.MarkupLine($"[green]✓[/] Generated SDD with [bold]{sddDoc!.CheckedItems}[/] checked items ([bold]{sddDoc.CompletionPercentage}%[/] of full checklist)");
            AnsiConsole.WriteLine();

            // Show summary table
            var table = new Table()
                .Border(TableBorder.Rounded)
                .AddColumn("Module")
                .AddColumn(new TableColumn("Required").Centered())
                .AddColumn(new TableColumn("Total").Centered())
                .AddColumn(new TableColumn("Coverage").Centered());

            foreach (var module in sddDoc.Modules.Where(m => m.CheckedItems > 0))
            {
                var pct = (double)module.CheckedItems / module.TotalItems * 100;
                var color = pct >= 70 ? "green" : pct >= 30 ? "yellow" : "red";
                table.AddRow(
                    $"M{module.Number} {module.Name}",
                    $"[{color}]{module.CheckedItems}[/]",
                    module.TotalItems.ToString(),
                    $"[{color}]{pct:F0}%[/]");
            }

            AnsiConsole.Write(table);
            AnsiConsole.WriteLine();

            // Step 5: Review and save
            AnsiConsole.Write(new Rule("[yellow]Step 5: Review & Save[/]").RuleStyle("grey"));
            AnsiConsole.WriteLine();

            var confirmed = AnsiConsole.Confirm(
                $"[cyan]Save this SDD document to:[/] [grey]{outputDir}[/]?");

            if (confirmed)
            {
                var savedPath = generator.SavePlanningDocument(sddDoc, outputDir);
                AnsiConsole.MarkupLine($"[green]✓ Saved:[/] [link]{savedPath}[/]");
                AnsiConsole.WriteLine();
                AnsiConsole.MarkupLine("[bold green]Planning complete![/] Review the SDD document, then use it as your development guide.");
                AnsiConsole.MarkupLine("[dim]Tip: Run [bold]sdd analyze <project-path>[/] after implementation to check your coverage.[/]");
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("\n[yellow]Cancelled.[/]");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
            return 1;
        }
    }
}
