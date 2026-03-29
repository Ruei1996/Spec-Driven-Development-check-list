// ProjectAnalyzerService — orchestrates the full SDD analysis pipeline.
//
// Architecture: Facade pattern over ProjectScanner, IAnalysisAiService, SddMarkdownParser
// Responsibilities:
//   - Scan project files and detect technologies
//   - Group modules by keyword similarity for targeted AI analysis
//   - Batch-call AI to analyze each group, with timeout + cancellation handling
//   - Parse AI responses and apply checked flags to SDD document
//   - Generate cross-module overall summary
//   - Report partial results (timeouts) for compliance decisions
//
// Token budgeting:
//   - GitHub Models free tier: 8,000 tokens per request
//   - Each group call uses ~2,570 tokens (system + requirements + code + response)
//   - Four groups × 2,570 + 800 (summary) = well within 8k limit
//   - Timeout: 45s per group × 4 groups + 60s summary ≈ 240s (4 min) worst case
//   - Handles slow models (gpt-5-mini) by catching timeouts and continuing
//
// Security:
//   - Memory cap on parsed ID arrays (MaxCheckedIdsPerBatch) prevents DOS
//   - JSON parse depth limit (MaxDepth=8) prevents deeply-nested explosion
//   - All exceptions narrowed to JsonException to avoid hiding unexpected bugs
//
// Progress reporting:
//   - Updates IProgress<T> callback with descriptive messages and percentages
//   - Groups occupy 20-80% of progress; summary occupies 85-100%
//   - Callers (AnalyzeCommand) can display live progress bar in terminal

using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

/// <summary>
/// Orchestrates the full SDD analysis pipeline:
/// scan → group files by module keywords → per-group AI analysis → overall summary → report.
///
/// Token budget strategy: GitHub Models free tier caps at 8,000 tokens per request.
/// Each call uses ~150 (system) + ~300 (requirements) + ~620 (code excerpts) + 1,500 (response)
/// ≈ 2,570 tokens. The four module groups produce four calls well within the limit.
/// </summary>
public class ProjectAnalyzerService
{
    private readonly IAnalysisAiService _ai;
    private readonly ProjectScanner _scanner;
    private readonly SddMarkdownParser _parser;

    // Keyword hints per module group.
    // Files are scored by how many group keywords appear in their path/header;
    // only the top-scoring excerpts are sent to the AI for that group.
    // This token-budgeting strategy lets us analyze the full project within the 8k limit.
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

    // Safety cap: ignore more than this many checked IDs from a single AI batch response
    // to guard against a runaway AI flooding the HashSet with fabricated entries.
    // This prevents a misbehaving model from creating a misleadingly high coverage report.
    private const int MaxCheckedIdsPerBatch = 500;

    // Per-request timeout for AnalyzeOneShot calls.
    // 45 s per group × 4 groups + 60 s summary = ~240 s (4 min) worst case.
    // Reduced from 90 s: GitHub Models free-tier generation typically starts within 30 s.
    private const int ModuleGroupTimeoutSeconds = 45;
    private const int SummaryTimeoutSeconds     = 60;

    // Max tokens budget for module group analysis calls.
    private const int ModuleGroupMaxTokens = 1_500;

    // Compiled once at class load time; reused by the JSON-parse fallback in ParseAnalysisResponse.
    // RegexOptions.Compiled eliminates repeated interpretation on every fallback invocation.
    private static readonly System.Text.RegularExpressions.Regex SddItemIdRegex =
        new(@"M\d+\.\d+\.\d+",
            System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new ProjectAnalyzerService.
    ///
    /// Parameters:
    ///   - ai: AI service implementation (injected for testability)
    /// </summary>
    public ProjectAnalyzerService(IAnalysisAiService ai)
    {
        _ai = ai;
        _scanner = new ProjectScanner();
        _parser = new SddMarkdownParser();
    }

    /// <summary>
    /// Full analysis pipeline. Reports progress via <paramref name="progress"/> (0–100%).
    ///
    /// Parameters:
    ///   - projectPath: absolute path to the project directory
    ///   - progress: optional callback for progress updates (message, percentage)
    ///   - ct: cancellation token (user Ctrl+C propagates; timeout fires separately)
    ///
    /// Returns:
    ///   - ProjectAnalysisReport with all findings, or partial report if groups timeout
    ///
    /// Behavior on timeout:
    ///   - Catches OperationCanceledException where !ct.IsCancellationRequested (timeout)
    ///   - Skips that group and continues with remaining groups
    ///   - Sets IsPartialResult = true and records group label in SkippedModuleGroups
    ///   - Propagates user cancellation (Ctrl+C) immediately
    ///
    /// Side effects:
    ///   - Scans disk for all source files
    ///   - Makes 4 AI API calls (one per module group) + 1 for overall summary
    ///   - May timeout on slow models (gpt-5-mini); timeouts are gracefully handled
    /// </summary>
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

        // Step 3: Analyze each module group with targeted file context.
        // Progress budget: groups occupy pct range [GroupsStartPct, GroupsStartPct+GroupsBudgetPct).
        // This spreads the 20-80% range evenly across 4 groups so the final summary has 85-100%.
        const int GroupsStartPct  = 20;
        const int GroupsBudgetPct = 60;

        var allCheckedIds = new HashSet<string>();
        var totalGroups = ModuleGroups.Length;

        for (int i = 0; i < totalGroups; i++)
        {
            var group = ModuleGroups[i];
            // Interpolate progress: group 0 → 20%, group 1 → 35%, group 2 → 50%, group 3 → 65%
            var pct = GroupsStartPct + (i * GroupsBudgetPct / totalGroups);
            progress?.Report(($"Analyzing: {group.Label}...", pct));

            var targetedContext = _scanner.BuildTargetedContext(
                projectPath, report.ScannedFiles, group.Keywords);

            var relevantModules = templateDoc.Modules
                .Where(m => group.ModuleNumbers.Contains(m.Number))
                .ToList();

            try
            {
                var result = await AnalyzeModuleGroupAsync(
                    targetedContext, relevantModules, report.DetectedTechnologies, ct);

                foreach (var moduleResult in result.ModuleResults)
                    report.ModuleResults.Add(moduleResult);

                foreach (var id in result.CheckedIds)
                    allCheckedIds.Add(id);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Per-request timeout fired (not user Ctrl+C). Skip this group and continue
                // so the remaining groups still produce results. This is the fix for models
                // like gpt-5-mini that respond slowly and caused progress to stall at 20%.
                progress?.Report(($"Timeout on '{group.Label}', skipping...", pct));

                // Record which group was skipped so the report can surface a prominent warning
                // and the caller can decide whether to block auto-commit of incomplete data.
                report.SkippedModuleGroups.Add(group.Label);
            }

            // Propagate user cancellation (Ctrl+C) immediately so the run stops cleanly.
            ct.ThrowIfCancellationRequested();
        }

        // Mark the report as partial whenever at least one group timed out.
        // Consumers (ReportGenerator, AnalyzeCommand) use this flag to warn users
        // and to avoid silently committing a misleadingly low coverage document.
        if (report.SkippedModuleGroups.Count > 0)
            report.IsPartialResult = true;

        // Guard: if ALL groups timed out, the report is entirely empty.
        // Surface this clearly rather than silently producing a blank checklist.
        if (allCheckedIds.Count == 0 && report.ModuleResults.Count == 0)
        {
            report.OverallSuggestions.Add(
                "All module groups timed out — no AI analysis data was collected. " +
                "Try a faster model (gpt-4o-mini) or increase the per-request timeout.");
        }

        // Step 4: Apply checks to SDD document, then invalidate the per-module count
        // caches so TotalItems/CheckedItems reflect the newly set IsChecked flags.
        progress?.Report(("Generating SDD document...", 85));
        foreach (var module in templateDoc.Modules)
        {
            foreach (var sub in module.Subsections)
            foreach (var item in sub.Items)
                item.IsChecked = allCheckedIds.Contains(item.Id);

            // Invalidate after bulk mutation so cached counts are recomputed correctly.
            // Without this, CheckedItems would return a stale value from before the loop.
            module.InvalidateCountCache();
        }

        report.SddDocument = templateDoc;

        // Step 5: Generate overall summary (metadata only — no code context needed)
        progress?.Report(("Generating final report...", 93));
        await GenerateOverallSummaryAsync(report, ct);

        progress?.Report(("Analysis complete!", 100));
        return report;
    }

    /// <summary>
    /// Calls the AI to analyze one module group with targeted code context.
    /// Returns parsed module results and a HashSet of checked item IDs.
    ///
    /// Parameters:
    ///   - targetedContext: code excerpts relevant to this module group
    ///   - modules: SDD modules to analyze (e.g., M1–M4)
    ///   - technologies: detected project technologies (e.g., "React", "Express.js")
    ///   - ct: cancellation token (respects timeout + user Ctrl+C)
    ///
    /// Returns:
    ///   - ModuleResults: per-module findings (pros, cons, suggestions, implemented/missing items)
    ///   - CheckedIds: HashSet of item IDs found to be implemented
    /// </summary>
    private async Task<(List<ModuleAnalysisResult> ModuleResults, HashSet<string> CheckedIds)>
        AnalyzeModuleGroupAsync(
            string targetedContext,
            List<SddModule> modules,
            List<string> technologies,
            CancellationToken ct)
    {
        // Compact item list: "M1.1.1=Create with validation" — saves ~60% tokens vs full description.
        // This is critical because we're already token-constrained by the 8k free tier limit.
        var modulesList = modules.Select(m =>
        {
            var items = m.AllItems.Select(i =>
            {
                // Truncate long descriptions to 70 chars to keep tokens low.
                var shortDesc = i.Description.Length > 70
                    ? i.Description[..70].TrimEnd() + "…"
                    : i.Description;
                // Strip bold markers (**) which only add formatting tokens, not semantic value.
                shortDesc = shortDesc.Replace("**", "");
                return $"{i.Id}:{shortDesc}";
            });
            return $"[{m.Number}]{m.Name}\n{string.Join("\n", items)}";
        });

        // Concise system prompt — every saved token counts toward the 8k limit.
        const string systemPrompt =
            """
            SDD audit. Given code excerpts, return JSON identifying which requirements are met.
            {"checkedIds":["M1.1.1"],"moduleAnalyses":[{"moduleNumber":"一","moduleName":"...",
            "pros":["..."],"cons":["..."],"suggestions":["..."],"goodPractices":["..."]}]}
            Rules: check only with clear evidence; 2-3 items per list; valid JSON only.
            """;

        // Cap technology list length to avoid runaway token usage if the scanner detects
        // many frameworks/libraries.
        var tech = string.Join(", ", technologies.Take(6));
        var userPrompt =
            $"Tech: {tech}\n\n" +
            $"Requirements:\n{string.Join("\n\n", modulesList)}\n\n" +
            $"Code (relevant excerpts):\n{targetedContext}";

        var jsonResponse = await _ai.AnalyzeOneShot(
            systemPrompt, userPrompt, ct,
            maxTokens: ModuleGroupMaxTokens,
            timeoutSeconds: ModuleGroupTimeoutSeconds);

        return ParseAnalysisResponse(jsonResponse, modules);
    }

    /// <summary>
    /// Parses a JSON response from the AI analysis call.
    ///
    /// Expected JSON structure:
    /// {
    ///   "checkedIds": ["M1.1.1", "M2.1.2", ...],
    ///   "moduleAnalyses": [
    ///     {
    ///       "moduleNumber": "一",
    ///       "moduleName": "CRUD Operations",
    ///       "pros": ["..."],
    ///       "cons": ["..."],
    ///       "suggestions": ["..."],
    ///       "goodPractices": ["..."]
    ///     }
    ///   ]
    /// }
    ///
    /// Applies safety caps and json parse depth limits to prevent DOS attacks.
    /// Falls back to regex extraction if JSON parsing fails.
    ///
    /// Parameters:
    ///   - json: raw JSON response from the AI
    ///   - modules: the SDD modules being analyzed (for item partitioning)
    ///
    /// Returns:
    ///   - ModuleResults: parsed per-module analysis
    ///   - CheckedIds: HashSet of item IDs found to be implemented
    ///
    /// Security:
    ///   - MaxDepth=8 prevents deeply-nested JSON explosions (CWE-400)
    ///   - MaxCheckedIdsPerBatch caps parsed IDs (CWE-400)
    /// </summary>
    internal static (List<ModuleAnalysisResult> ModuleResults, HashSet<string> CheckedIds)
        ParseAnalysisResponse(string json, List<SddModule> modules)
    {
        var results = new List<ModuleAnalysisResult>();
        var checkedIds = new HashSet<string>();

        try
        {
            var cleaned = GitHubCopilotService.StripMarkdownCodeFence(json);

            // Limit nesting depth and apply a per-batch ID cap to guard against
            // a runaway AI response flooding the results with fabricated entries.
            // MaxDepth=8 is sufficient for the expected structure without allowing
            // deeply nested edge cases that could consume excessive memory.
            var docOptions = new System.Text.Json.JsonDocumentOptions
            {
                MaxDepth = 8,
                AllowTrailingCommas = true
            };
            // 'using' ensures the pooled read buffer inside JsonDocument is returned promptly.
            // Without it the buffer lives until the next GC, increasing peak memory.
            using var doc = System.Text.Json.JsonDocument.Parse(cleaned, docOptions);
            var root = doc.RootElement;

            if (root.TryGetProperty("checkedIds", out var idsEl))
                // Take() bounds the extraction to MaxCheckedIdsPerBatch so a misbehaving
                // AI can't flood the report with 10k made-up item IDs.
                foreach (var id in idsEl.EnumerateArray().Take(MaxCheckedIdsPerBatch))
                    checkedIds.Add(id.GetString() ?? "");

            if (root.TryGetProperty("moduleAnalyses", out var analysesEl))
            {
                foreach (var analysis in analysesEl.EnumerateArray())
                {
                    var result = new ModuleAnalysisResult
                    {
                        ModuleNumber = analysis.TryGetProperty("moduleNumber", out var n)
                            ? n.GetString() ?? "" : "",
                        ModuleName = analysis.TryGetProperty("moduleName", out var mn)
                            ? mn.GetString() ?? "" : "",
                    };

                    result.Pros           = ReadStringList(analysis, "pros");
                    result.Cons           = ReadStringList(analysis, "cons");
                    result.Suggestions    = ReadStringList(analysis, "suggestions");
                    result.GoodPractices  = ReadStringList(analysis, "goodPractices");

                    // Map implemented vs missing items for this module.
                    var moduleItems = modules
                        .FirstOrDefault(m => m.Number == result.ModuleNumber)?.AllItems.ToList()
                        ?? new List<SddChecklistItem>();

                    // Single-pass partition: checkedIds is a HashSet so Contains() is O(1).
                    // Splitting into two LINQ passes would iterate moduleItems twice and allocate
                    // two intermediate enumerators — a single foreach halves that cost.
                    var implemented = new List<string>(moduleItems.Count);
                    var missing     = new List<string>(moduleItems.Count);
                    foreach (var item in moduleItems)
                    {
                        // Build human-readable strings: "M1.1.1: Create with validation"
                        var formatted = $"{item.Id}: {item.Description}";
                        if (checkedIds.Contains(item.Id))
                            implemented.Add(formatted);
                        else
                            missing.Add(formatted);
                    }
                    result.ImplementedItems = implemented;
                    result.MissingItems     = missing;

                    results.Add(result);
                }
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Fallback: extract any item IDs that look like M\d+.\d+.\d+ from the raw text.
            // Narrowed from catch (Exception) to avoid silently swallowing unexpected bugs
            // (ArgumentNullException, OverflowException, etc.) that should surface.
            // Apply the same 500-ID cap as the normal JSON path to bound memory usage (CWE-400).
            // SddItemIdRegex is compiled (RegexOptions.Compiled) so this hot fallback path
            // pays no repeated interpretation overhead.
            var idMatches = SddItemIdRegex.Matches(json);
            foreach (System.Text.RegularExpressions.Match m in
                idMatches.Cast<System.Text.RegularExpressions.Match>().Take(MaxCheckedIdsPerBatch))
                checkedIds.Add(m.Value);
        }

        return (results, checkedIds);
    }

    /// <summary>
    /// Extracts a string list from a JSON element by property name.
    ///
    /// Parameters:
    ///   - el: JsonElement to read from
    ///   - propertyName: property name (e.g., "pros", "cons")
    ///
    /// Returns:
    ///   - List of non-empty strings from the array property
    ///   - Empty list if property doesn't exist or is not an array
    /// </summary>
    internal static List<string> ReadStringList(System.Text.Json.JsonElement el, string propertyName)
    {
        if (!el.TryGetProperty(propertyName, out var arr)) return new();
        return arr.EnumerateArray()
            .Select(i => i.GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    /// <summary>
    /// Calls the AI to generate an overall summary of the analysis across all modules.
    /// Updates report.OverallPros, OverallCons, and OverallSuggestions.
    ///
    /// This call is optional (fails gracefully) because module results are more important.
    /// The summary is metadata-only (no code context), so token use is minimal.
    ///
    /// Parameters:
    ///   - report: the report being built (modified in-place)
    ///   - ct: cancellation token (respects timeout + user Ctrl+C)
    ///
    /// Side effects:
    ///   - Updates report.OverallPros, OverallCons, OverallSuggestions
    ///   - On timeout or parse error, adds a fallback message to OverallSuggestions
    /// </summary>
    private async Task GenerateOverallSummaryAsync(
        ProjectAnalysisReport report,
        CancellationToken ct)
    {
        // Summary call sends NO code — only metadata — so token use is minimal (~800 tokens).
        // This lets us make the call even when earlier group calls consumed most of the budget.
        const string systemPrompt =
            """
            Summarize an SDD audit. Return JSON only:
            {"overallPros":["..."],"overallCons":["..."],"overallSuggestions":["..."]}
            3 items max per list. No markdown.
            """;

        // Compress module results to a summary line: "一:5ok/3miss; 二:8ok/2miss; ..."
        // This is compact enough to fit in a small prompt while giving the AI context
        // about which modules passed/failed so it can generate cross-module insights.
        var modulesSummary = string.Join("; ", report.ModuleResults.Select(m =>
            $"{m.ModuleNumber}:{m.ImplementedItems.Count}ok/{m.MissingItems.Count}miss"));

        var userPrompt =
            $"Project:{report.ProjectName} " +
            $"Tech:{string.Join(",", report.DetectedTechnologies.Take(5))} " +
            $"Coverage:{report.SddDocument.CheckedItems}/{report.SddDocument.TotalItems}" +
            $"({report.CoveragePercentage:F0}%) " +
            $"Modules:[{modulesSummary}]";

        try
        {
            var json = await _ai.AnalyzeOneShot(
                systemPrompt, userPrompt, ct,
                maxTokens: 600,
                timeoutSeconds: SummaryTimeoutSeconds);

            // Use the shared fence-stripping utility for consistent behaviour across all AI calls.
            var cleaned = GitHubCopilotService.StripMarkdownCodeFence(json);

            var docOptions = new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true };
            // 'using' returns the pooled JSON buffer immediately after parsing.
            using var doc = System.Text.Json.JsonDocument.Parse(cleaned, docOptions);
            var root = doc.RootElement;

            report.OverallPros         = ReadStringList(root, "overallPros");
            report.OverallCons         = ReadStringList(root, "overallCons");
            report.OverallSuggestions  = ReadStringList(root, "overallSuggestions");
        }
        catch (OperationCanceledException)
        {
            // Single handler — if/else avoids fragile catch-ordering dependency.
            // We distinguish cancellation reason to avoid hiding a user Ctrl+C behind
            // a fallback message about a timeout.
            if (ct.IsCancellationRequested) throw; // user Ctrl+C — propagate
            // Per-request timeout — summary is non-critical, fall through to default message.
            report.OverallSuggestions.Add(
                "Summary timed out. Please review module results above.");
        }
        catch (System.Text.Json.JsonException)
        {
            // Suppress JSON parse errors so a malformed summary response doesn't abort
            // the whole analysis. The module results (steps 1-4) are still valid.
            // Narrowed from catch (Exception) to let unexpected bugs surface.
            report.OverallSuggestions.Add(
                "Unable to generate overall summary. Please review module results above.");
        }
    }
}
