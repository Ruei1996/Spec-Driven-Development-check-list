using System.CommandLine;
using SddChecklist.Cli.Commands;
using SddChecklist.Core.Services;

// Load .env file before processing any commands
DotenvLoader.Load();

var tokenOption = new Option<string?>("--token", new[] { "-t" })
{
    Description = "GitHub Personal Access Token (or set GITHUB_TOKEN env var)"
};

var outputOption = new Option<string?>("--output", new[] { "-o" })
{
    Description = "Output directory for generated files (default: current directory)"
};

// ── plan command ──────────────────────────────────────────────────────────────
var planCommand = new Command("plan",
    "Part 1: Interactively plan your project with AI and generate a customized SDD checklist");
planCommand.Add(tokenOption);
planCommand.Add(outputOption);
planCommand.SetAction(async (ParseResult result, CancellationToken ct) =>
    await PlanCommand.ExecuteAsync(
        result.GetValue(tokenOption),
        result.GetValue(outputOption),
        ct));

// ── analyze command ───────────────────────────────────────────────────────────
var pathArgument = new Argument<string>("project-path")
{
    Description = "Path to the project directory to analyze"
};

var analyzeCommand = new Command("analyze",
    "Part 2: Auto-scan a project and generate an SDD coverage report + checklist");
analyzeCommand.Add(pathArgument);
analyzeCommand.Add(tokenOption);
analyzeCommand.Add(outputOption);
analyzeCommand.SetAction(async (ParseResult result, CancellationToken ct) =>
    await AnalyzeCommand.ExecuteAsync(
        result.GetValue(pathArgument)!,
        result.GetValue(tokenOption),
        result.GetValue(outputOption),
        ct));

// ── root command ──────────────────────────────────────────────────────────────
var rootCommand = new RootCommand(
    "SDD Checklist Tool — Spec-Driven Development assistant powered by GitHub Copilot AI");
rootCommand.Add(planCommand);
rootCommand.Add(analyzeCommand);

return await rootCommand.Parse(args).InvokeAsync();
