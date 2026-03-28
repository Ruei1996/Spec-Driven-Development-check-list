using FluentAssertions;
using SddChecklist.Core.Models;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Integration;

/// <summary>
/// Integration tests that exercise the full embedded-resource parsing path.
/// These depend on SddChecklist.md being correctly embedded in SddChecklist.Core.dll.
/// If these tests fail, check that:
///   1. The .csproj includes SddChecklist.md as an EmbeddedResource
///   2. The resource name matches the expected namespace path
///   3. The markdown structure matches the hardcoded expectations (18 modules, etc.)
/// </summary>
public class SddMarkdownParserIntegrationTests
{
    private readonly SddMarkdownParser _parser = new();

    // Parsed once for the entire test class; each [Fact] only reads this shared document.
    // Avoids 8 redundant embedded-resource stream reads (I/O + full parse per test) — O(1) per test instead of O(n).
    private static readonly SddDocument _embeddedDoc =
        new SddMarkdownParser().ParseFromEmbeddedResource();

    [Fact]
    public void ParseFromEmbeddedResource_ReturnsNonNullDocument()
    {
        // ParseFromEmbeddedResource reads the embedded SddChecklist.md file
        // and returns a valid SddDocument. Should never be null.
        _embeddedDoc.Should().NotBeNull();
    }

    [Fact]
    public void ParseFromEmbeddedResource_Has18Modules()
    {
        // The embedded SddChecklist.md contains exactly 18 module sections.
        // This is a stability test: if someone accidentally modifies the embedded file,
        // this test will fail immediately.
        _embeddedDoc.Modules.Should().HaveCount(18);
    }

    [Fact]
    public void ParseFromEmbeddedResource_FirstModuleIsNumberOne()
    {
        // The first module should be numbered "一" (Chinese numeral 1).
        // This verifies the parsing correctly identifies the first module header.
        _embeddedDoc.Modules[0].Number.Should().Be("一");
    }

    [Fact]
    public void ParseFromEmbeddedResource_LastModuleIsNumberEighteen()
    {
        // The last module should be numbered "十八" (Chinese numeral 18).
        // This verifies that all modules are parsed and correctly ordered.
        _embeddedDoc.Modules[^1].Number.Should().Be("十八");
    }

    [Fact]
    public void ParseFromEmbeddedResource_AllModulesHaveItems()
    {
        // Every module in the specification should contain at least one checklist item.
        // If a module has zero items, it's malformed or incomplete.
        foreach (var module in _embeddedDoc.Modules)
            module.TotalItems.Should().BeGreaterThan(0,
                because: $"module {module.Number} ({module.Name}) should have checklist items");
    }

    [Fact]
    public void ParseFromEmbeddedResource_ItemsAreUncheckedByDefault()
    {
        // The template file should have all items unchecked (no pre-marked requirements).
        // When a user starts a new project analysis, they begin with 0% completion.
        _embeddedDoc.CheckedItems.Should().Be(0,
            because: "the embedded template should have all items unchecked");
    }

    [Fact]
    public void ParseFromEmbeddedResource_CompletionPercentageIsZero()
    {
        // Since all items are unchecked, completion percentage should be 0%.
        _embeddedDoc.CompletionPercentage.Should().Be(0);
    }

    [Fact]
    public void ParseFromEmbeddedResource_RoundTrip_PreservesItemCount()
    {
        // Critical test: parse embedded resource → serialize to markdown → parse again.
        // This validates that the entire round-trip preserves all data (no items lost).
        // Uses _embeddedDoc (read-only); ToMarkdown does not mutate its argument.
        var doc         = _embeddedDoc;
        var totalBefore = doc.TotalItems;

        var markdown    = _parser.ToMarkdown(doc);
        var reparsed    = _parser.Parse(markdown);

        reparsed.TotalItems.Should().Be(totalBefore,
            because: "round-tripping through ToMarkdown→Parse must not lose items");
    }

    [Fact]
    public void ParseFromEmbeddedResource_AllItemIdsMatchExpectedFormat()
    {
        // Every checklist item ID must follow the format M<digits>.<digits>.<digits>
        // (e.g., M1.1.1, M2.3.5, etc.). This is a critical contract for the analysis system.
        var allItems = _embeddedDoc.Modules
            .SelectMany(m => m.AllItems)
            .ToList();

        allItems.Should().NotBeEmpty();
        // Every item ID must match the pattern M<digits>.<digits>.<digits>
        allItems.Should().AllSatisfy(item =>
            item.Id.Should().MatchRegex(@"^M\d+\.\d+\.\d+$",
                because: $"item '{item.Id}' should follow the M<n>.<n>.<n> convention"));
    }
}
