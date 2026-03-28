using FluentAssertions;
using SddChecklist.Core.Models;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

public class SddMarkdownParserTests
{
    private readonly SddMarkdownParser _parser = new();

    // ── Module header parsing ─────────────────────────────────────────────────

    [Fact]
    public void Parse_DetectsModuleHeader()
    {
        // Test basic module header detection: "## 模組一：CRUD Operations" should
        // create a module with Number="一" and Name="CRUD Operations".
        var doc = _parser.Parse("## 模組一：CRUD Operations\n");
        doc.Modules.Should().ContainSingle();
        doc.Modules[0].Number.Should().Be("一");
        doc.Modules[0].Name.Should().Be("CRUD Operations");
    }

    [Fact]
    public void Parse_DetectsMultipleModules()
    {
        // Verify that the parser correctly handles multiple sequential module headers.
        // Each module should be added to the document independently.
        var md = "## 模組一：Module A\n## 模組二：Module B\n";
        var doc = _parser.Parse(md);
        doc.Modules.Should().HaveCount(2);
        doc.Modules[0].Number.Should().Be("一");
        doc.Modules[1].Number.Should().Be("二");
    }

    // ── Subsection header parsing ─────────────────────────────────────────────

    [Fact]
    public void Parse_DetectsSubsectionHeader()
    {
        // Test subsection detection: "### 1.1 Login" under a module header.
        // Subsections must be preceded by a module header to be associated with it.
        var md = "## 模組一：Auth\n### 1.1 Login\n";
        var doc = _parser.Parse(md);
        doc.Modules[0].Subsections.Should().ContainSingle();
        doc.Modules[0].Subsections[0].Number.Should().Be("1.1");
        doc.Modules[0].Subsections[0].Name.Should().Be("Login");
    }

    [Fact]
    public void Parse_IgnoresSubsectionWithoutCurrentModule()
    {
        // Orphan subsections (without a preceding module) should be silently ignored.
        // This prevents data corruption when the markdown structure is malformed.
        var md = "### 1.1 Orphan Subsection\n## 模組一：Real Module\n";
        var doc = _parser.Parse(md);
        doc.Modules.Should().ContainSingle();
        doc.Modules[0].Subsections.Should().BeEmpty();
    }

    // ── Checklist item parsing ────────────────────────────────────────────────

    [Fact]
    public void Parse_DetectsUncheckedItem()
    {
        // Test unchecked item: "- [ ] **M1.1.1** The system shall do X"
        // Should create an item with IsChecked=false and the correct ID and description.
        var md = "## 模組一：M\n### 1.1 S\n- [ ] **M1.1.1** The system shall do X\n";
        var doc = _parser.Parse(md);
        var item = doc.Modules[0].Subsections[0].Items[0];
        item.Id.Should().Be("M1.1.1");
        item.IsChecked.Should().BeFalse();
        item.Description.Should().Be("The system shall do X");
    }

    [Fact]
    public void Parse_DetectsCheckedItem_LowercaseX()
    {
        // Test checked item with lowercase 'x': "- [x] **M1.1.2** Implemented"
        // Both 'x' and 'X' should be accepted as markers for checked items.
        var md = "## 模組一：M\n### 1.1 S\n- [x] **M1.1.2** Implemented\n";
        var doc = _parser.Parse(md);
        doc.Modules[0].Subsections[0].Items[0].IsChecked.Should().BeTrue();
    }

    [Fact]
    public void Parse_DetectsCheckedItem_UppercaseX()
    {
        // Test checked item with uppercase 'X': "- [X] **M1.1.3** Also implemented"
        var md = "## 模組一：M\n### 1.1 S\n- [X] **M1.1.3** Also implemented\n";
        var doc = _parser.Parse(md);
        doc.Modules[0].Subsections[0].Items[0].IsChecked.Should().BeTrue();
    }

    [Fact]
    public void Parse_IgnoresItemWithoutCurrentSubsection()
    {
        // Items without a subsection context should be skipped.
        // This prevents orphan items from being associated with the wrong subsection.
        var md = "## 模組一：M\n- [ ] **M1.1.1** Orphan item\n";
        var doc = _parser.Parse(md);
        doc.Modules[0].Subsections.Should().BeEmpty();
    }

    [Fact]
    public void Parse_IgnoresUnrecognisedLines()
    {
        // Lines that don't match any parser pattern (module, subsection, or item)
        // should be silently ignored without breaking the parse.
        var md = "## 模組一：M\n### 1.1 S\nSome random text\n- [ ] **M1.1.1** Valid item\n";
        var doc = _parser.Parse(md);
        // Only one item, the random text is ignored.
        doc.Modules[0].Subsections[0].Items.Should().ContainSingle();
    }

    [Fact]
    public void Parse_ResetsSubsectionWhenNewModuleStarts()
    {
        // When a new module header is encountered, the current subsection context
        // must be reset. Items that follow should be associated with the new module's subsections.
        var md = """
            ## 模組一：A
            ### 1.1 S1
            - [ ] **M1.1.1** item
            ## 模組二：B
            - [ ] **M1.1.1** orphan (no subsection in module two)
            """;
        var doc = _parser.Parse(md);
        // Module 二 has no subsection, so the orphan item should not appear.
        doc.Modules[1].Subsections.Should().BeEmpty();
    }

    // ── ToMarkdown ────────────────────────────────────────────────────────────

    [Fact]
    public void ToMarkdown_ContainsProjectName()
    {
        // The project name should be included in the generated markdown output
        // (typically in a title or header).
        var doc = new SddDocument { ProjectName = "MyProject" };
        _parser.ToMarkdown(doc).Should().Contain("MyProject");
    }

    [Fact]
    public void ToMarkdown_WritesCorrectFormatForUncheckedItem()
    {
        // Unchecked items should be formatted as "- [ ] **ID** Description"
        var doc = BuildMinimalDoc(false);
        _parser.ToMarkdown(doc).Should().Contain("- [ ] **M1.1.1**");
    }

    [Fact]
    public void ToMarkdown_WritesCorrectFormatForCheckedItem()
    {
        // Checked items should be formatted as "- [x] **ID** Description"
        // (lowercase 'x' is the standard markdown convention).
        var doc = BuildMinimalDoc(true);
        _parser.ToMarkdown(doc).Should().Contain("- [x] **M1.1.1**");
    }

    [Fact]
    public void ToMarkdown_IncludesNotes_AsBlockquote()
    {
        // Notes should be rendered as blockquotes ("> Note text")
        // for visual distinction from the item description.
        var doc = BuildMinimalDoc(false);
        doc.Modules[0].Subsections[0].Items[0].Notes = "My note";
        _parser.ToMarkdown(doc).Should().Contain("> My note");
    }

    [Fact]
    public void ToMarkdown_IncludesModuleHeader()
    {
        // Module headers should be formatted as "## 模組<NUM>：<NAME>"
        var doc = BuildMinimalDoc(false);
        _parser.ToMarkdown(doc).Should().Contain("## 模組一：Test Module");
    }

    [Fact]
    public void ToMarkdown_IncludesSubsectionHeader()
    {
        // Subsection headers should be formatted as "### <NUM> <NAME>"
        var doc = BuildMinimalDoc(false);
        _parser.ToMarkdown(doc).Should().Contain("### 1.1 Test Subsection");
    }

    // ── Round-trip ────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_ToMarkdown_RoundTrip_PreservesStructure()
    {
        // Critical test: parse → serialize → parse should preserve all information.
        // This validates that ToMarkdown produces output that Parse can faithfully reconstruct.
        const string md = """
            ## 模組一：CRUD Operations

            ### 1.1 Basic CRUD

            - [ ] **M1.1.1** The system shall support create
            - [x] **M1.1.2** The system shall support read

            """;

        var doc = _parser.Parse(md);
        var serialised = _parser.ToMarkdown(doc);
        var reparsed = _parser.Parse(serialised);

        reparsed.Modules.Should().HaveCount(1);
        reparsed.Modules[0].Number.Should().Be("一");
        reparsed.Modules[0].Subsections[0].Items.Should().HaveCount(2);
        reparsed.Modules[0].Subsections[0].Items[0].IsChecked.Should().BeFalse();
        reparsed.Modules[0].Subsections[0].Items[1].IsChecked.Should().BeTrue();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Factory to build a minimal valid document for serialization tests.
    // The isChecked parameter controls whether the single item is marked as checked.
    private static SddDocument BuildMinimalDoc(bool isChecked)
    {
        var doc = new SddDocument { ProjectName = "Test" };
        var module = new SddModule { Number = "一", Name = "Test Module" };
        var sub = new SddSubsection { Number = "1.1", Name = "Test Subsection" };
        sub.Items.Add(new SddChecklistItem
        {
            Id = "M1.1.1",
            Description = "Test item",
            IsChecked = isChecked
        });
        module.Subsections.Add(sub);
        doc.Modules.Add(module);
        return doc;
    }
}
