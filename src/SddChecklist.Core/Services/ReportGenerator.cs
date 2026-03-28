using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

public class ReportGenerator
{
    private readonly SddMarkdownParser _parser = new();

    public string GenerateAnalysisReportMarkdown(ProjectAnalysisReport report)
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("# SDD Analysis Report");
        sb.AppendLine();
        sb.AppendLine($"**Project:** {report.ProjectName}");
        sb.AppendLine($"**Path:** `{report.ProjectPath}`");
        sb.AppendLine($"**Analyzed:** {report.AnalyzedAt:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine($"**Technologies:** {string.Join(", ", report.DetectedTechnologies)}");
        sb.AppendLine($"**Files Scanned:** {report.ScannedFiles.Count}");
        sb.AppendLine();

        // Coverage summary
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Overall Coverage");
        sb.AppendLine();

        var covered = report.TotalChecked;
        var total = report.TotalItems;
        var pct = report.CoveragePercentage;
        var bar = BuildProgressBar(pct, 30);

        sb.AppendLine($"```");
        sb.AppendLine($"  Coverage:  {bar} {pct:F1}%");
        sb.AppendLine($"  Checked:   {covered} / {total} items");
        sb.AppendLine($"```");
        sb.AppendLine();

        // Module summary table
        sb.AppendLine("## Module Summary");
        sb.AppendLine();
        sb.AppendLine("| Module | Implemented | Total | % |");
        sb.AppendLine("|--------|-------------|-------|---|");

        foreach (var module in report.SddDocument.Modules)
        {
            var modulePct = module.TotalItems > 0
                ? (double)module.CheckedItems / module.TotalItems * 100
                : 0;
            var statusIcon = modulePct >= 80 ? "✅" : modulePct >= 40 ? "⚠️" : "❌";
            sb.AppendLine($"| {statusIcon} M{module.Number} {module.Name} | {module.CheckedItems} | {module.TotalItems} | {modulePct:F0}% |");
        }

        sb.AppendLine();

        // Overall pros/cons/suggestions
        if (report.OverallPros.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("## Overall Assessment");
            sb.AppendLine();
            sb.AppendLine("### Strengths");
            foreach (var pro in report.OverallPros)
                sb.AppendLine($"- ✅ {pro}");
            sb.AppendLine();
        }

        if (report.OverallCons.Count > 0)
        {
            sb.AppendLine("### Weaknesses");
            foreach (var con in report.OverallCons)
                sb.AppendLine($"- ❌ {con}");
            sb.AppendLine();
        }

        if (report.OverallSuggestions.Count > 0)
        {
            sb.AppendLine("### Priority Improvements");
            for (int i = 0; i < report.OverallSuggestions.Count; i++)
                sb.AppendLine($"{i + 1}. {report.OverallSuggestions[i]}");
            sb.AppendLine();
        }

        // Per-module detail
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Module-by-Module Analysis");
        sb.AppendLine();

        foreach (var moduleResult in report.ModuleResults)
        {
            sb.AppendLine($"### Module {moduleResult.ModuleNumber}: {moduleResult.ModuleName}");
            sb.AppendLine();

            if (moduleResult.GoodPractices.Count > 0)
            {
                sb.AppendLine("**Good Practices Observed:**");
                foreach (var gp in moduleResult.GoodPractices)
                    sb.AppendLine($"- ✅ {gp}");
                sb.AppendLine();
            }

            if (moduleResult.Pros.Count > 0)
            {
                sb.AppendLine("**Pros:**");
                foreach (var pro in moduleResult.Pros)
                    sb.AppendLine($"- {pro}");
                sb.AppendLine();
            }

            if (moduleResult.Cons.Count > 0)
            {
                sb.AppendLine("**Cons:**");
                foreach (var con in moduleResult.Cons)
                    sb.AppendLine($"- {con}");
                sb.AppendLine();
            }

            if (moduleResult.Suggestions.Count > 0)
            {
                sb.AppendLine("**Suggestions:**");
                foreach (var s in moduleResult.Suggestions)
                    sb.AppendLine($"- 💡 {s}");
                sb.AppendLine();
            }

            if (moduleResult.ImplementedItems.Count > 0)
            {
                sb.AppendLine("<details>");
                sb.AppendLine("<summary>Implemented Items</summary>");
                sb.AppendLine();
                foreach (var item in moduleResult.ImplementedItems)
                    sb.AppendLine($"- ✅ {item}");
                sb.AppendLine();
                sb.AppendLine("</details>");
                sb.AppendLine();
            }

            if (moduleResult.MissingItems.Count > 0)
            {
                sb.AppendLine("<details>");
                sb.AppendLine("<summary>Missing / Not Implemented</summary>");
                sb.AppendLine();
                foreach (var item in moduleResult.MissingItems)
                    sb.AppendLine($"- ❌ {item}");
                sb.AppendLine();
                sb.AppendLine("</details>");
                sb.AppendLine();
            }
        }

        // Scanned files
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine("<summary>Scanned Files</summary>");
        sb.AppendLine();
        foreach (var file in report.ScannedFiles)
            sb.AppendLine($"- `{file}`");
        sb.AppendLine();
        sb.AppendLine("</details>");

        return sb.ToString();
    }

    public string GenerateSddDocument(SddDocument doc)
    {
        return _parser.ToMarkdown(doc);
    }

    private static string BuildProgressBar(double percentage, int width)
    {
        var filled = (int)(percentage / 100 * width);
        return "[" + new string('█', filled) + new string('░', width - filled) + "]";
    }

    public (string reportPath, string sddPath) SaveOutputs(
        ProjectAnalysisReport report,
        string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var timestamp = report.AnalyzedAt.ToString("yyyyMMdd-HHmm");
        var safeName = string.Concat(report.ProjectName
            .Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));

        var reportPath = Path.Combine(outputDirectory, $"SDD-Report-{safeName}-{timestamp}.md");
        var sddPath = Path.Combine(outputDirectory, $"SDD-Checklist-{safeName}-{timestamp}.md");

        File.WriteAllText(reportPath, GenerateAnalysisReportMarkdown(report));
        File.WriteAllText(sddPath, GenerateSddDocument(report.SddDocument));

        return (reportPath, sddPath);
    }

    public string SavePlanningDocument(SddDocument doc, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var timestamp = doc.GeneratedAt.ToString("yyyyMMdd-HHmm");
        var safeName = string.Concat(doc.ProjectName
            .Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));

        var sddPath = Path.Combine(outputDirectory, $"SDD-Plan-{safeName}-{timestamp}.md");
        File.WriteAllText(sddPath, GenerateSddDocument(doc));

        return sddPath;
    }
}
