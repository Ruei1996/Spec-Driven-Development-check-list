using FluentAssertions;
using SddChecklist.Core.Models;
using Xunit;

namespace SddChecklist.Tests.Models;

public class ProjectAnalysisReportTests
{
    // Factory helper: builds a document with a single module containing N items,
    // with the first checkedCount items marked as checked.
    private static SddDocument MakeDocWith(int total, int checkedCount)
    {
        var doc = new SddDocument();
        var module = new SddModule { Number = "一", Name = "M" };
        var sub = new SddSubsection { Number = "1.1", Name = "S" };
        for (int i = 0; i < total; i++)
            sub.Items.Add(new SddChecklistItem { IsChecked = i < checkedCount });
        module.Subsections.Add(sub);
        doc.Modules.Add(module);
        return doc;
    }

    // ── Default values ────────────────────────────────────────────────────────

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Verify zero-initialized state for a new report.
        // Critical for reports that are built incrementally (e.g., during analysis).
        var report = new ProjectAnalysisReport();

        report.ProjectPath.Should().BeEmpty();
        report.ProjectName.Should().BeEmpty();
        report.ScannedFiles.Should().BeEmpty();
        report.DetectedTechnologies.Should().BeEmpty();
        report.ModuleResults.Should().BeEmpty();
        report.OverallPros.Should().BeEmpty();
        report.OverallCons.Should().BeEmpty();
        report.OverallSuggestions.Should().BeEmpty();
        report.IsPartialResult.Should().BeFalse();
        report.SkippedModuleGroups.Should().BeEmpty();
    }

    // ── Convenience delegations ───────────────────────────────────────────────

    [Fact]
    public void TotalChecked_DelegatesToSddDocument()
    {
        // TotalChecked is a convenience property that delegates to SddDocument.CheckedItems.
        // This test ensures the delegation works correctly (5 total, 3 checked).
        var report = new ProjectAnalysisReport { SddDocument = MakeDocWith(5, 3) };
        report.TotalChecked.Should().Be(3);
    }

    [Fact]
    public void TotalItems_DelegatesToSddDocument()
    {
        // TotalItems delegates to SddDocument.TotalItems.
        var report = new ProjectAnalysisReport { SddDocument = MakeDocWith(7, 0) };
        report.TotalItems.Should().Be(7);
    }

    [Fact]
    public void CoveragePercentage_DelegatesToSddDocument()
    {
        // CoveragePercentage delegates to SddDocument.CompletionPercentage.
        // Test: 2 of 4 items = 50%.
        var report = new ProjectAnalysisReport { SddDocument = MakeDocWith(4, 2) };
        report.CoveragePercentage.Should().Be(50.0);
    }

    // ── Reliability flags ─────────────────────────────────────────────────────

    [Fact]
    public void IsPartialResult_DefaultsFalse()
    {
        // IsPartialResult defaults to false, indicating a complete analysis.
        new ProjectAnalysisReport().IsPartialResult.Should().BeFalse();
    }

    [Fact]
    public void SkippedModuleGroups_InitialisedToEmptyList()
    {
        // SkippedModuleGroups must be initialized to a non-null empty list
        // (not null, which would cause NRE when adding items).
        new ProjectAnalysisReport().SkippedModuleGroups.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public void IsPartialResult_CanBeSetToTrue()
    {
        // IsPartialResult can be set to true to flag incomplete analysis
        // (e.g., some AI calls timed out).
        var report = new ProjectAnalysisReport { IsPartialResult = true };
        report.IsPartialResult.Should().BeTrue();
    }

    [Fact]
    public void SkippedModuleGroups_CanBePopulated()
    {
        // SkippedModuleGroups stores human-readable names of module groups that failed
        // (e.g., "CRUD, Auth" when the AI timed out analyzing those modules).
        var report = new ProjectAnalysisReport();
        report.SkippedModuleGroups.Add("CRUD, Auth");
        report.SkippedModuleGroups.Should().ContainSingle("CRUD, Auth");
    }

    // ── ModuleAnalysisResult defaults ─────────────────────────────────────────

    [Fact]
    public void ModuleAnalysisResult_DefaultValues_AreEmptyLists()
    {
        // ModuleAnalysisResult is a nested DTO that stores analysis results for a single module.
        // All collections should default to empty lists (not null) to support safe iteration.
        var r = new ModuleAnalysisResult();
        r.ImplementedItems.Should().BeEmpty();
        r.MissingItems.Should().BeEmpty();
        r.Pros.Should().BeEmpty();
        r.Cons.Should().BeEmpty();
        r.Suggestions.Should().BeEmpty();
        r.GoodPractices.Should().BeEmpty();
    }
}
