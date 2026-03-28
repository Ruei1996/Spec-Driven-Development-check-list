using System.Reflection;
using System.Text.RegularExpressions;
using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

/// <summary>
/// Parses and serialises the SDD checklist Markdown format.
///
/// Expected format:
/// <code>
/// ## 模組一：Module Name
/// ### 1.1 Subsection Name
/// - [ ] **M1.1.1** Description text
/// - [x] **M1.1.2** Already-checked item
/// </code>
///
/// The compiled Regex patterns are created once at class load time and reused
/// across all Parse calls to avoid repeated compilation overhead.
/// </summary>
public class SddMarkdownParser
{
    // Pattern: "## 模組一：Module Name"
    // Group 1 = module number (Chinese numeral), Group 2 = module name
    private static readonly Regex ModuleHeaderRegex =
        new(@"^## 模組(\S+)：(.+)$", RegexOptions.Compiled);

    // Pattern: "### 1.1 Subsection Name"
    // Group 1 = subsection number (e.g. "1.1"), Group 2 = subsection name
    private static readonly Regex SubsectionHeaderRegex =
        new(@"^### (\d+\.\d+) (.+)$", RegexOptions.Compiled);

    // Pattern: "- [ ] **M1.1.1** Description" or "- [x] **M1.1.2** Description"
    // Group 1 = check state (' ' or 'x'), Group 2 = item ID, Group 3 = description
    private static readonly Regex ChecklistItemRegex =
        new(@"^- \[( |x|X)\] \*\*([A-Z]\d+\.\d+\.\d+)\*\* (.+)$", RegexOptions.Compiled);

    /// <summary>
    /// Loads SddChecklist.md from the embedded resources of the executing assembly
    /// and parses it into an <see cref="SddDocument"/>.
    /// Throws <see cref="InvalidOperationException"/> if the resource is missing
    /// (would indicate a build configuration error).
    /// </summary>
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

    /// <summary>
    /// Parses a Markdown string in SDD checklist format into an <see cref="SddDocument"/>.
    /// Lines that match no pattern are silently ignored.
    /// </summary>
    public SddDocument Parse(string markdown)
    {
        var doc = new SddDocument();
        SddModule? currentModule = null;
        SddSubsection? currentSubsection = null;

        foreach (var rawLine in markdown.Split('\n'))
        {
            var line = rawLine.TrimEnd();

            // Check for a module header first (highest structural priority).
            var moduleMatch = ModuleHeaderRegex.Match(line);
            if (moduleMatch.Success)
            {
                currentModule = new SddModule
                {
                    Number = moduleMatch.Groups[1].Value,
                    Name   = moduleMatch.Groups[2].Value.Trim()
                };
                doc.Modules.Add(currentModule);
                currentSubsection = null; // reset subsection context on new module
                continue;
            }

            // Then check for a subsection header.
            var subsectionMatch = SubsectionHeaderRegex.Match(line);
            if (subsectionMatch.Success && currentModule != null)
            {
                currentSubsection = new SddSubsection
                {
                    Number = subsectionMatch.Groups[1].Value,
                    Name   = subsectionMatch.Groups[2].Value.Trim()
                };
                currentModule.Subsections.Add(currentSubsection);
                continue;
            }

            // Finally, check for a checklist item line.
            var itemMatch = ChecklistItemRegex.Match(line);
            if (itemMatch.Success && currentSubsection != null)
            {
                currentSubsection.Items.Add(new SddChecklistItem
                {
                    Id          = itemMatch.Groups[2].Value,
                    IsChecked   = itemMatch.Groups[1].Value.Equals("x", StringComparison.OrdinalIgnoreCase),
                    Description = itemMatch.Groups[3].Value.Trim()
                });
            }
        }

        return doc;
    }

    /// <summary>
    /// Serialises an <see cref="SddDocument"/> back to the SDD checklist Markdown format,
    /// including a metadata header and all module/subsection/item structure.
    /// The output is round-trip compatible with <see cref="Parse"/>.
    /// </summary>
    public string ToMarkdown(SddDocument doc)
    {
        var sb = new System.Text.StringBuilder();

        // Document header (metadata block)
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

                    // Optional reviewer notes are rendered as a blockquote below the item.
                    if (!string.IsNullOrEmpty(item.Notes))
                        sb.AppendLine($"  > {item.Notes}");
                }

                sb.AppendLine();
            }
        }

        return sb.ToString();
    }
}
