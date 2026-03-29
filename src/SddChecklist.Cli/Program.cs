// Entrypoint for the SDD Checklist CLI tool.
//
// Architecture: System.CommandLine 3.0 with async command handlers
// Dependencies: System.CommandLine, SddChecklist.Core, Spectre.Console
//
// Workflow:
// 1. DotenvLoader.Load() initializes environment variables from .env (if present)
// 2. Shared options (--token, --output) are defined once and reused by both commands
// 3. plan command: interactive 5-step wizard for project planning with AI
// 4. analyze command: batch scanner for coverage analysis against an SDD template
// 5. ParseResult.InvokeAsync() executes the selected command's action handler

using System.CommandLine;
using SddChecklist.Cli.Commands;
using SddChecklist.Core.Services;

// Load .env before any command runs so GITHUB_TOKEN / SDD_AI_MODEL are available.
DotenvLoader.Load();

// ── Shared options (reused by both plan and analyze) ────────────────────────

var tokenOption = new Option<string?>("--token", new[] { "-t" })
{
    Description = "GitHub Personal Access Token (or set GITHUB_TOKEN env var)"
};

var outputOption = new Option<string?>("--output", new[] { "-o" })
{
    Description = "Output directory for generated files (default: current directory)"
};

// ── plan command ─────────────────────────────────────────────────────────────
// Interactive multi-step wizard: gather project info → AI discussion → generate SDD plan.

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
// One-shot scanner: scan project → AI analysis per module group → save report + checklist.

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

// System.CommandLine 3.0-preview: Parse returns a ParseResult; InvokeAsync executes the action.
return await rootCommand.Parse(args).InvokeAsync();
