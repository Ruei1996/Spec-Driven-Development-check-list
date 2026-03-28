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

        // Step 2: Build code context
        progress?.Report(("Building code context...", 15));
        var codeContext = _scanner.BuildCodeContext(projectPath, report.ScannedFiles);

        // Step 3: Load SDD template
        var templateDoc = _parser.ParseFromEmbeddedResource();
        templateDoc.ProjectName = report.ProjectName;

        // Step 4: Analyze modules in groups
        var moduleGroups = new[]
        {
            (Modules: new[] { "一", "二", "三", "四" }, Label: "CRUD, Auth, UI, Visualization"),
            (Modules: new[] { "五", "六", "七", "八" }, Label: "CI/CD, Testing, Quality, Security"),
            (Modules: new[] { "九", "十", "十一", "十二" }, Label: "Performance, Database, Payments, Monitoring"),
            (Modules: new[] { "十三", "十四", "十五", "十六", "十七", "十八" }, Label: "Config, Packages, Fault Tolerance, UI Progress, Code Perf, Architecture")
        };

        var allCheckedIds = new HashSet<string>();
        var totalGroups = moduleGroups.Length;

        for (int i = 0; i < totalGroups; i++)
        {
            var group = moduleGroups[i];
            var pct = 20 + (i * 60 / totalGroups);
            progress?.Report(($"Analyzing: {group.Label}...", pct));

            var relevantModules = templateDoc.Modules
                .Where(m => group.Modules.Contains(m.Number))
                .ToList();

            var result = await AnalyzeModuleGroupAsync(
                codeContext, relevantModules, report.DetectedTechnologies, ct);

            foreach (var moduleResult in result.ModuleResults)
                report.ModuleResults.Add(moduleResult);

            foreach (var id in result.CheckedIds)
                allCheckedIds.Add(id);

            ct.ThrowIfCancellationRequested();
        }

        // Step 5: Apply checks to SDD document
        progress?.Report(("Generating SDD document...", 85));
        foreach (var module in templateDoc.Modules)
        foreach (var sub in module.Subsections)
        foreach (var item in sub.Items)
            item.IsChecked = allCheckedIds.Contains(item.Id);

        report.SddDocument = templateDoc;

        // Step 6: Generate overall summary
        progress?.Report(("Generating final report...", 93));
        await GenerateOverallSummaryAsync(report, codeContext, ct);

        progress?.Report(("Analysis complete!", 100));
        return report;
    }

    private async Task<(List<ModuleAnalysisResult> ModuleResults, HashSet<string> CheckedIds)>
        AnalyzeModuleGroupAsync(
            string codeContext,
            List<SddModule> modules,
            List<string> technologies,
            CancellationToken ct)
    {
        var modulesList = modules.Select(m =>
        {
            var items = m.AllItems.Select(i => $"  - {i.Id}: {i.Description}");
            return $"Module {m.Number} ({m.Name}):\n{string.Join("\n", items)}";
        });

        var systemPrompt = """
            You are an expert software architect performing a Spec-Driven Development (SDD) audit.
            Analyze the provided code and determine which SDD checklist items are implemented.

            Response format (STRICT JSON):
            {
              "checkedIds": ["M1.1.1", "M2.1.1"],
              "moduleAnalyses": [
                {
                  "moduleNumber": "一",
                  "moduleName": "CRUD 功能設計",
                  "pros": ["list of good implementations found"],
                  "cons": ["list of issues or missing items"],
                  "suggestions": ["actionable improvement suggestions"],
                  "goodPractices": ["examples of good practices observed"]
                }
              ]
            }

            Rules:
            - Only check an item if there is clear evidence in the code.
            - Be conservative: partial implementation does not count as checked.
            - Provide 2-5 items per list in moduleAnalyses.
            - Return ONLY valid JSON, no markdown code blocks.
            """;

        var userPrompt = $"""
            Detected Technologies: {string.Join(", ", technologies)}

            SDD Items to evaluate:
            {string.Join("\n\n", modulesList)}

            Code context (project source files):
            {codeContext[..Math.Min(codeContext.Length, 80_000)]}
            """;

        var jsonResponse = await _ai.AnalyzeOneShot(systemPrompt, userPrompt, ct);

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
        string codeContext,
        CancellationToken ct)
    {
        var systemPrompt = """
            You are an expert software architect. Based on the SDD analysis results provided,
            generate a concise overall project summary. Return STRICT JSON:
            {
              "overallPros": ["3-5 overall strengths"],
              "overallCons": ["3-5 overall weaknesses"],
              "overallSuggestions": ["3-5 priority improvement suggestions"]
            }
            Return ONLY valid JSON, no markdown.
            """;

        var coverageInfo = $"Coverage: {report.SddDocument.CheckedItems}/{report.SddDocument.TotalItems} items ({report.CoveragePercentage}%)";
        var techInfo = $"Technologies: {string.Join(", ", report.DetectedTechnologies)}";
        var modulesSummary = string.Join("\n", report.ModuleResults.Select(m =>
            $"Module {m.ModuleNumber} ({m.ModuleName}): {m.ImplementedItems.Count} implemented, {m.MissingItems.Count} missing"));

        var userPrompt = $"""
            Project: {report.ProjectName}
            {techInfo}
            {coverageInfo}

            Module Analysis Summary:
            {modulesSummary}
            """;

        try
        {
            var json = await _ai.AnalyzeOneShot(systemPrompt, userPrompt, ct);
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
