using System.Reflection;
using System.Text.RegularExpressions;
using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

public class SddMarkdownParser
{
    private static readonly Regex ModuleHeaderRegex =
        new(@"^## 模組(\S+)：(.+)$", RegexOptions.Compiled);

    private static readonly Regex SubsectionHeaderRegex =
        new(@"^### (\d+\.\d+) (.+)$", RegexOptions.Compiled);

    private static readonly Regex ChecklistItemRegex =
        new(@"^- \[( |x|X)\] \*\*([A-Z]\d+\.\d+\.\d+)\*\* (.+)$", RegexOptions.Compiled);

    public SddDocument ParseFromEmbeddedResource()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("SddChecklist.md"))
            ?? throw new InvalidOperationException("SddChecklist.md resource not found.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public SddDocument Parse(string markdown)
    {
        var doc = new SddDocument();
        SddModule? currentModule = null;
        SddSubsection? currentSubsection = null;

        foreach (var rawLine in markdown.Split('\n'))
        {
            var line = rawLine.TrimEnd();

            var moduleMatch = ModuleHeaderRegex.Match(line);
            if (moduleMatch.Success)
            {
                currentModule = new SddModule
                {
                    Number = moduleMatch.Groups[1].Value,
                    Name = moduleMatch.Groups[2].Value.Trim()
                };
                doc.Modules.Add(currentModule);
                currentSubsection = null;
                continue;
            }

            var subsectionMatch = SubsectionHeaderRegex.Match(line);
            if (subsectionMatch.Success && currentModule != null)
            {
                currentSubsection = new SddSubsection
                {
                    Number = subsectionMatch.Groups[1].Value,
                    Name = subsectionMatch.Groups[2].Value.Trim()
                };
                currentModule.Subsections.Add(currentSubsection);
                continue;
            }

            var itemMatch = ChecklistItemRegex.Match(line);
            if (itemMatch.Success && currentSubsection != null)
            {
                currentSubsection.Items.Add(new SddChecklistItem
                {
                    Id = itemMatch.Groups[2].Value,
                    IsChecked = itemMatch.Groups[1].Value.Equals("x", StringComparison.OrdinalIgnoreCase),
                    Description = itemMatch.Groups[3].Value.Trim()
                });
            }
        }

        return doc;
    }

    public string ToMarkdown(SddDocument doc)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# SDD Checklist — Spec-Driven Development");
        sb.AppendLine($"> Project: **{doc.ProjectName}**");
        sb.AppendLine($"> Description: {doc.Description}");
        sb.AppendLine($"> Generated: {doc.GeneratedAt:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine($"> Version: {doc.Version}");
        sb.AppendLine($"> Coverage: {doc.CheckedItems}/{doc.TotalItems} ({doc.CompletionPercentage}%)");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        foreach (var module in doc.Modules)
        {
            sb.AppendLine($"## 模組{module.Number}：{module.Name}");
            sb.AppendLine();

            foreach (var subsection in module.Subsections)
            {
                sb.AppendLine($"### {subsection.Number} {subsection.Name}");
                sb.AppendLine();

                foreach (var item in subsection.Items)
                {
                    var check = item.IsChecked ? "x" : " ";
                    sb.AppendLine($"- [{check}] **{item.Id}** {item.Description}");
                    if (!string.IsNullOrEmpty(item.Notes))
                        sb.AppendLine($"  > {item.Notes}");
                }

                sb.AppendLine();
            }
        }

        return sb.ToString();
    }
}
