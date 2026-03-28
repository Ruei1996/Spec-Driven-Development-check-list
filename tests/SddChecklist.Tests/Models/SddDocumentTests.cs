using FluentAssertions;
using SddChecklist.Core.Models;
using Xunit;

namespace SddChecklist.Tests.Models;

public class SddDocumentTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    // Factory to build a document with a single module containing N items,
    // with the first checkedCount items marked as checked.
    private static SddModule MakeModule(int total, int checkedCount)
    {
        var module = new SddModule { Number = "一", Name = "M" };
        var sub = new SddSubsection { Number = "1.1", Name = "S" };
        for (int i = 0; i < total; i++)
            sub.Items.Add(new SddChecklistItem { IsChecked = i < checkedCount });
        module.Subsections.Add(sub);
        return module;
    }

    // ── Default values ────────────────────────────────────────────────────────

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Verify zero-initialized state for a new document.
        // This is important for document initialization before parsing.
        var doc = new SddDocument();
        doc.ProjectName.Should().BeEmpty();
        doc.Description.Should().BeEmpty();
        doc.Version.Should().Be("1.0.0");
        doc.GeneratedBy.Should().Be("SDD Checklist Tool");
        doc.Modules.Should().BeEmpty();
    }

    // ── TotalItems ────────────────────────────────────────────────────────────

    [Fact]
    public void TotalItems_ReturnsZeroForEmptyDocument()
    {
        // Edge case: documents without modules should report 0 items.
        new SddDocument().TotalItems.Should().Be(0);
    }

    [Fact]
    public void TotalItems_SumsAcrossModules()
    {
        // TotalItems must aggregate items from all modules in the document.
        // Test with 2 modules: 3 + 4 items = 7 total.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(3, 0));
        doc.Modules.Add(MakeModule(4, 0));
        doc.TotalItems.Should().Be(7);
    }

    // ── CheckedItems ──────────────────────────────────────────────────────────

    [Fact]
    public void CheckedItems_ReturnsZeroWhenNoneChecked()
    {
        // When all items across all modules are unchecked, CheckedItems must be 0.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(3, 0));
        doc.CheckedItems.Should().Be(0);
    }

    [Fact]
    public void CheckedItems_SumsAcrossModules()
    {
        // CheckedItems aggregates counts across all modules.
        // Test: module 1 has 2 checked (of 5), module 2 has 3 checked (of 3) → total 5.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(5, 2)); // 2 checked
        doc.Modules.Add(MakeModule(3, 3)); // 3 checked
        doc.CheckedItems.Should().Be(5);
    }

    // ── CompletionPercentage ──────────────────────────────────────────────────

    [Fact]
    public void CompletionPercentage_ReturnsZeroWhenNoItems()
    {
        // Edge case: percentage should be 0 when there are no items to check
        // (avoids division by zero).
        new SddDocument().CompletionPercentage.Should().Be(0);
    }

    [Fact]
    public void CompletionPercentage_Returns100WhenAllChecked()
    {
        // When all items are checked, percentage must be exactly 100.0.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(4, 4));
        doc.CompletionPercentage.Should().Be(100.0);
    }

    [Fact]
    public void CompletionPercentage_CalculatesCorrectly()
    {
        // Functional test: 1 checked of 4 total = 25%.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(4, 1)); // 1 of 4 = 25%
        doc.CompletionPercentage.Should().Be(25.0);
    }

    [Fact]
    public void CompletionPercentage_RoundsToOneDecimal()
    {
        // Percentage should be rounded to 1 decimal place for display.
        // Test: 1/3 = 33.3333... must be truncated/rounded to 33.3.
        var doc = new SddDocument();
        doc.Modules.Add(MakeModule(3, 1)); // 1/3 = 33.3333...
        doc.CompletionPercentage.Should().Be(33.3);
    }
}
