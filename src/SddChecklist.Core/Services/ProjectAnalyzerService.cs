using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

public class ProjectAnalyzerService
{
    private readonly GitHubCopilotService _ai;
    private readonly ProjectScanner _scanner;
    private readonly SddMarkdownParser _parser;

    public ProjectAnalyzerService(GitHubCopilotService ai)
    {
        _ai = ai;
        _scanner = new ProjectScanner();
        _parser = new SddMarkdownParser();
    }

    // Keyword hints per module group — used to score and select the most
    // relevant source files before sending them to the AI.
    private static readonly (string[] ModuleNumbers, string Label, string[] Keywords)[] ModuleGroups =
    {
        (
            new[] { "一", "二", "三", "四" },
            "CRUD, Auth, UI, Visualization",
            new[] { "controller", "repository", "service", "model", "entity", "crud",
                    "create", "update", "delete", "auth", "login", "register", "jwt",
                    "token", "refresh", "password", "role", "permission", "rbac",
                    "theme", "chart", "dashboard", "pagination" }
        ),
        (
            new[] { "五", "六", "七", "八" },
            "CI/CD, Testing, Quality, Security",
            new[] { "test", "spec", "workflow", "github", "ci", "pipeline", "deploy",
                    "security", "middleware", "cors", "csrf", "helmet", "sanitize",
                    "validate", "inject", "xss", "coverage", "lint", "format" }
        ),
        (
            new[] { "九", "十", "十一", "十二" },
            "Performance, Database, Payments, Monitoring",
            new[] { "cache", "redis", "queue", "rabbit", "kafka", "pool", "connection",
                    "migration", "payment", "stripe", "webhook", "log", "trace",
                    "metric", "monitor", "health", "prometheus", "retry", "circuit" }
        ),
        (
            new[] { "十三", "十四", "十五", "十六", "十七", "十八" },
            "Config, Packages, Fault Tolerance, Progress, Perf, Architecture",
            new[] { "config", "env", "environment", "setting", "retry", "fallback",
                    "graceful", "shutdown", "progress", "algorithm", "index",
                    "architecture", "plugin", "feature", "flag", "interface", "package" }
        )
    };

    public async Task<ProjectAnalysisReport> AnalyzeAsync(
        string projectPath,
        IProgress<(string message, int percent)>? progress = null,
        CancellationToken ct = default)
    {
        var report = new ProjectAnalysisReport
        {
            ProjectPath = projectPath,
            ProjectName = Path.GetFileName(projectPath.TrimEnd(Path.DirectorySeparatorChar)),
            AnalyzedAt = DateTime.UtcNow
        };

        // Step 1: Scan files
        progress?.Report(("Scanning project files...", 5));
        report.ScannedFiles = _scanner.ScanFiles(projectPath);
        report.DetectedTechnologies = _scanner.DetectTechnologies(report.ScannedFiles, projectPath);

        // Step 2: Load SDD template
        progress?.Report(("Loading SDD template...", 15));
        var templateDoc = _parser.ParseFromEmbeddedResource();
        templateDoc.ProjectName = report.ProjectName;

        // Step 3: Analyze each module group with targeted file context
        var allCheckedIds = new HashSet<string>();
        var totalGroups = ModuleGroups.Length;

        for (int i = 0; i < totalGroups; i++)
        {
            var group = ModuleGroups[i];
            var pct = 20 + (i * 60 / totalGroups);
            progress?.Report(($"Analyzing: {group.Label}...", pct));

            // Build a small, keyword-targeted code context for this group only
            var targetedContext = _scanner.BuildTargetedContext(
                projectPath, report.ScannedFiles, group.Keywords);

            var relevantModules = templateDoc.Modules
                .Where(m => group.ModuleNumbers.Contains(m.Number))
                .ToList();

            var result = await AnalyzeModuleGroupAsync(
                targetedContext, relevantModules, report.DetectedTechnologies, ct);

            foreach (var moduleResult in result.ModuleResults)
                report.ModuleResults.Add(moduleResult);

            foreach (var id in result.CheckedIds)
                allCheckedIds.Add(id);

            ct.ThrowIfCancellationRequested();
        }

        // Step 4: Apply checks to SDD document
        progress?.Report(("Generating SDD document...", 85));
        foreach (var module in templateDoc.Modules)
        foreach (var sub in module.Subsections)
        foreach (var item in sub.Items)
            item.IsChecked = allCheckedIds.Contains(item.Id);

        report.SddDocument = templateDoc;

        // Step 5: Generate overall summary (no code context needed — uses analysis results only)
        progress?.Report(("Generating final report...", 93));
        await GenerateOverallSummaryAsync(report, ct);

        progress?.Report(("Analysis complete!", 100));
        return report;
    }

    private async Task<(List<ModuleAnalysisResult> ModuleResults, HashSet<string> CheckedIds)>
        AnalyzeModuleGroupAsync(
            string targetedContext,
            List<SddModule> modules,
            List<string> technologies,
            CancellationToken ct)
    {
        // Compact item list: "M1.1.1=Create with validation" — saves ~60% tokens vs full description
        var modulesList = modules.Select(m =>
        {
            var items = m.AllItems.Select(i =>
            {
                var shortDesc = i.Description.Length > 70
                    ? i.Description[..70].TrimEnd() + "…"
                    : i.Description;
                // Strip markdown bold markers to reduce tokens
                shortDesc = shortDesc.Replace("**", "");
                return $"{i.Id}:{shortDesc}";
            });
            return $"[{m.Number}]{m.Name}\n{string.Join("\n", items)}";
        });

        // Concise system prompt — every saved token counts toward the 8k limit
        const string systemPrompt =
            """
            SDD audit. Given code excerpts, return JSON identifying which requirements are met.
            {"checkedIds":["M1.1.1"],"moduleAnalyses":[{"moduleNumber":"一","moduleName":"...",
            "pros":["..."],"cons":["..."],"suggestions":["..."],"goodPractices":["..."]}]}
            Rules: check only with clear evidence; 2-3 items per list; valid JSON only.
            """;

        var tech = string.Join(", ", technologies.Take(6)); // cap tech list length
        var userPrompt =
            $"Tech: {tech}\n\n" +
            $"Requirements:\n{string.Join("\n\n", modulesList)}\n\n" +
            $"Code (relevant excerpts):\n{targetedContext}";

        var jsonResponse = await _ai.AnalyzeOneShot(systemPrompt, userPrompt, ct, maxTokens: 1_500);

        return ParseAnalysisResponse(jsonResponse, modules);
    }

    private static (List<ModuleAnalysisResult> ModuleResults, HashSet<string> CheckedIds)
        ParseAnalysisResponse(string json, List<SddModule> modules)
    {
        var results = new List<ModuleAnalysisResult>();
        var checkedIds = new HashSet<string>();

        try
        {
            // Clean JSON
            var cleaned = json.Trim();
            if (cleaned.StartsWith("```"))
            {
                var lines = cleaned.Split('\n');
                cleaned = string.Join("\n", lines.Skip(1).TakeWhile(l => !l.TrimStart().StartsWith("```")));
            }

            var doc = System.Text.Json.JsonDocument.Parse(cleaned);
            var root = doc.RootElement;

            // Parse checked IDs
            if (root.TryGetProperty("checkedIds", out var idsEl))
                foreach (var id in idsEl.EnumerateArray())
                    checkedIds.Add(id.GetString() ?? "");

            // Parse module analyses
            if (root.TryGetProperty("moduleAnalyses", out var analysesEl))
            {
                foreach (var analysis in analysesEl.EnumerateArray())
                {
                    var result = new ModuleAnalysisResult
                    {
                        ModuleNumber = analysis.TryGetProperty("moduleNumber", out var n) ? n.GetString() ?? "" : "",
                        ModuleName = analysis.TryGetProperty("moduleName", out var mn) ? mn.GetString() ?? "" : "",
                    };

                    result.Pros = ReadStringList(analysis, "pros");
                    result.Cons = ReadStringList(analysis, "cons");
                    result.Suggestions = ReadStringList(analysis, "suggestions");
                    result.GoodPractices = ReadStringList(analysis, "goodPractices");

                    // Map implemented vs missing
                    var moduleItems = modules
                        .FirstOrDefault(m => m.Number == result.ModuleNumber)?.AllItems.ToList()
                        ?? new List<SddChecklistItem>();

                    result.ImplementedItems = moduleItems
                        .Where(i => checkedIds.Contains(i.Id))
                        .Select(i => $"{i.Id}: {i.Description}")
                        .ToList();

                    result.MissingItems = moduleItems
                        .Where(i => !checkedIds.Contains(i.Id))
                        .Select(i => $"{i.Id}: {i.Description}")
                        .ToList();

                    results.Add(result);
                }
            }
        }
        catch
        {
            // Fallback: extract any item IDs mentioned
            var idMatches = System.Text.RegularExpressions.Regex.Matches(json, @"M\d+\.\d+\.\d+");
            foreach (System.Text.RegularExpressions.Match m in idMatches)
                checkedIds.Add(m.Value);
        }

        return (results, checkedIds);
    }

    private static List<string> ReadStringList(System.Text.Json.JsonElement el, string propertyName)
    {
        if (!el.TryGetProperty(propertyName, out var arr)) return new();
        return arr.EnumerateArray()
            .Select(i => i.GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    private async Task GenerateOverallSummaryAsync(
        ProjectAnalysisReport report,
        CancellationToken ct)
    {
        // Summary call sends NO code — only analysis metadata, so token use is minimal
        const string systemPrompt =
            """
            Summarize an SDD audit. Return JSON only:
            {"overallPros":["..."],"overallCons":["..."],"overallSuggestions":["..."]}
            3 items max per list. No markdown.
            """;

        var modulesSummary = string.Join("; ", report.ModuleResults.Select(m =>
            $"{m.ModuleNumber}:{m.ImplementedItems.Count}ok/{m.MissingItems.Count}miss"));

        var userPrompt =
            $"Project:{report.ProjectName} " +
            $"Tech:{string.Join(",", report.DetectedTechnologies.Take(5))} " +
            $"Coverage:{report.SddDocument.CheckedItems}/{report.SddDocument.TotalItems}({report.CoveragePercentage:F0}%) " +
            $"Modules:[{modulesSummary}]";

        try
        {
            var json = await _ai.AnalyzeOneShot(systemPrompt, userPrompt, ct, maxTokens: 600);
            var cleaned = json.Trim().TrimStart('`').TrimEnd('`');
            if (cleaned.StartsWith("json")) cleaned = cleaned[4..].Trim();

            var doc = System.Text.Json.JsonDocument.Parse(cleaned);
            var root = doc.RootElement;

            report.OverallPros = ReadStringList(root, "overallPros");
            report.OverallCons = ReadStringList(root, "overallCons");
            report.OverallSuggestions = ReadStringList(root, "overallSuggestions");
        }
        catch
        {
            report.OverallSuggestions.Add("Unable to generate overall summary. Please review module results above.");
        }
    }
}
