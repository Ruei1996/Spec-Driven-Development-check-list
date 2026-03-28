using FluentAssertions;
using Moq;
using SddChecklist.Core.Models;
using SddChecklist.Core.Services;
using System.Text.Json;
using Xunit;

namespace SddChecklist.Tests.Services;

public class ProjectAnalyzerServiceTests : IDisposable
{
    // Temp project directory used for AnalyzeAsync integration tests.
    // Using a unique GUID ensures no collisions if tests run in parallel.
    private readonly string _projectDir =
        Path.Combine(Path.GetTempPath(), $"sdd_analyzer_{Guid.NewGuid():N}");

    public ProjectAnalyzerServiceTests()
    {
        Directory.CreateDirectory(_projectDir);
        // Create a minimal source file so ScanFiles has something to work with.
        // Without this, the scanner might return 0 files and the AI wouldn't receive context.
        File.WriteAllText(Path.Combine(_projectDir, "Program.cs"), "Console.WriteLine(\"hello\");");
    }

    public void Dispose()
    {
        // Test isolation: clean up the entire temp directory tree.
        if (Directory.Exists(_projectDir))
            Directory.Delete(_projectDir, recursive: true);
    }

    // ── ParseAnalysisResponse — valid JSON ────────────────────────────────────

    [Fact]
    public void ParseAnalysisResponse_ParsesCheckedIds()
    {
        // ParseAnalysisResponse should extract the checkedIds array from the JSON response.
        // Test: JSON contains M1.1.1 and M1.1.2 as checked; module has 3 total items.
        var json = BuildGroupJson(new[] { "M1.1.1", "M1.1.2" });
        var modules = BuildModules("一", new[] { "M1.1.1", "M1.1.2", "M1.1.3" });

        var (_, checkedIds) = ProjectAnalyzerService.ParseAnalysisResponse(json, modules);

        checkedIds.Should().Contain("M1.1.1").And.Contain("M1.1.2");
        checkedIds.Should().NotContain("M1.1.3");
    }

    [Fact]
    public void ParseAnalysisResponse_ParsesModuleAnalyses()
    {
        // ParseAnalysisResponse should extract per-module analysis results
        // (pros, cons, suggestions, etc.) and map them to ModuleAnalysisResult objects.
        var json = BuildGroupJson(
            new[] { "M1.1.1" },
            pros: new[] { "Good pattern" },
            cons: new[] { "Missing docs" });
        var modules = BuildModules("一", new[] { "M1.1.1" });

        var (results, _) = ProjectAnalyzerService.ParseAnalysisResponse(json, modules);

        results.Should().ContainSingle();
        results[0].ModuleNumber.Should().Be("一");
        results[0].Pros.Should().Contain("Good pattern");
        results[0].Cons.Should().Contain("Missing docs");
    }

    [Fact]
    public void ParseAnalysisResponse_MapsImplementedAndMissingItems()
    {
        // Given a list of checked IDs from the AI, map them to ImplementedItems and
        // the remaining IDs to MissingItems (not checked).
        // Test: M1.1.1 is checked, M1.1.2 is not.
        var json    = BuildGroupJson(new[] { "M1.1.1" });
        var modules = BuildModules("一", new[] { "M1.1.1", "M1.1.2" });

        var (results, _) = ProjectAnalyzerService.ParseAnalysisResponse(json, modules);

        results.Should().ContainSingle();
        results[0].ImplementedItems.Should().ContainSingle(i => i.Contains("M1.1.1"));
        results[0].MissingItems.Should().ContainSingle(i => i.Contains("M1.1.2"));
    }

    [Fact]
    public void ParseAnalysisResponse_FallsBackToRegex_WhenJsonInvalid()
    {
        // When JSON is malformed, fall back to regex extraction of M-prefixed IDs.
        // This handles AI responses that mention requirements but aren't structured JSON.
        var raw     = "I think M1.1.1 and M2.2.2 are implemented";
        var modules = BuildModules("一", new[] { "M1.1.1" });

        var (_, checkedIds) = ProjectAnalyzerService.ParseAnalysisResponse(raw, modules);

        checkedIds.Should().Contain("M1.1.1").And.Contain("M2.2.2");
    }

    [Fact]
    public void ParseAnalysisResponse_ReturnsEmptyLists_ForEmptyJson()
    {
        // Empty JSON object "{}" should parse successfully (no error),
        // returning empty results and checked IDs lists.
        var modules = BuildModules("一", new[] { "M1.1.1" });
        var (results, ids) = ProjectAnalyzerService.ParseAnalysisResponse("{}", modules);

        results.Should().BeEmpty();
        ids.Should().BeEmpty();
    }

    [Fact]
    public void ParseAnalysisResponse_RespectsMaxCheckedIdsBatchLimit()
    {
        // ParseAnalysisResponse enforces a 500-ID safety cap to prevent the AI from
        // sending unreasonably large lists (which could indicate a parsing error or attack).
        // Test: 600 IDs in JSON, but only ~500 should be accepted.
        var ids = Enumerable.Range(1, 600).Select(i => $"M1.1.{i}").ToArray();
        var idsJson = "[" + string.Join(",", ids.Select(id => $"\"{id}\"")) + "]";
        var json    = $"{{\"checkedIds\":{idsJson},\"moduleAnalyses\":[]}}";
        var modules = BuildModules("一", ids.Take(10).ToArray());

        var (_, checkedIds) = ProjectAnalyzerService.ParseAnalysisResponse(json, modules);

        // Only up to 500 should be accepted.
        checkedIds.Count.Should().BeLessOrEqualTo(500);
    }

    [Fact]
    public void ParseAnalysisResponse_HandlesModuleNotFoundGracefully()
    {
        // If the JSON references a module number that doesn't exist in the module list,
        // gracefully handle it without throwing (empty implemented/missing items).
        var json    = BuildGroupJson(new[] { "M1.1.1" }, moduleNumber: "九九");
        var modules = BuildModules("一", new[] { "M1.1.1" });

        var (results, _) = ProjectAnalyzerService.ParseAnalysisResponse(json, modules);

        // Result should be produced but implemented/missing items would be empty (unknown module).
        results.Should().ContainSingle();
        results[0].ImplementedItems.Should().BeEmpty();
        results[0].MissingItems.Should().BeEmpty();
    }

    // ── ReadStringList ────────────────────────────────────────────────────────

    [Fact]
    public void ReadStringList_ReturnsEmptyList_WhenPropertyMissing()
    {
        // ReadStringList is a JSON utility that safely extracts string arrays.
        // If the property doesn't exist, return empty list (no error).
        using var doc  = JsonDocument.Parse("{\"other\": [\"a\"]}");
        var result = ProjectAnalyzerService.ReadStringList(doc.RootElement, "missing");
        result.Should().BeEmpty();
    }

    [Fact]
    public void ReadStringList_ReturnsStringList_WhenPropertyPresent()
    {
        // Extract a JSON array of strings from the document.
        using var doc = JsonDocument.Parse("{\"items\":[\"alpha\",\"beta\"]}");
        var result = ProjectAnalyzerService.ReadStringList(doc.RootElement, "items");
        result.Should().BeEquivalentTo(new[] { "alpha", "beta" });
    }

    [Fact]
    public void ReadStringList_FiltersOutNullOrEmptyStrings()
    {
        // JSON arrays might contain null values or empty strings (data quality issues).
        // Filter them out to produce a clean list.
        using var doc = JsonDocument.Parse("{\"items\":[\"good\",\"\",\"also good\"]}");
        var result = ProjectAnalyzerService.ReadStringList(doc.RootElement, "items");
        result.Should().BeEquivalentTo(new[] { "good", "also good" });
    }

    // ── AnalyzeAsync with mocked AI ───────────────────────────────────────────

    [Fact]
    public async Task AnalyzeAsync_ReturnsReport_WhenAiSucceeds()
    {
        // Integration test: AnalyzeAsync orchestrates the full workflow
        // (scan files, build context, call AI, parse response, generate report).
        // Use a mocked AI to avoid network calls.
        var mockAi = new Mock<IAnalysisAiService>();
        SetupMockSuccess(mockAi);

        var svc    = new ProjectAnalyzerService(mockAi.Object);
        var report = await svc.AnalyzeAsync(_projectDir);

        report.Should().NotBeNull();
        report.ProjectName.Should().Be(Path.GetFileName(_projectDir));
        report.IsPartialResult.Should().BeFalse();
    }

    [Fact]
    public async Task AnalyzeAsync_SetsIsPartialResult_WhenGroupTimesOut()
    {
        // When one AI call times out (but others succeed), IsPartialResult should be true.
        // Use SetupSequence to simulate different responses for each group.
        var mockAi = new Mock<IAnalysisAiService>();
        // First call: timeout (OperationCanceledException without user-cancel)
        // Subsequent calls: success
        mockAi.SetupSequence(a => a.AnalyzeOneShot(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<int>(), It.IsAny<int>()))
            .ThrowsAsync(new OperationCanceledException()) // group 1 times out
            .ReturnsAsync(BuildSuccessGroupJson())          // group 2 ok
            .ReturnsAsync(BuildSuccessGroupJson())          // group 3 ok
            .ReturnsAsync(BuildSuccessGroupJson())          // group 4 ok
            .ReturnsAsync(BuildSummaryJson());              // overall summary

        var svc    = new ProjectAnalyzerService(mockAi.Object);
        var report = await svc.AnalyzeAsync(_projectDir);

        report.IsPartialResult.Should().BeTrue();
        report.SkippedModuleGroups.Should().HaveCount(1);
    }

    [Fact]
    public async Task AnalyzeAsync_PopulatesSkippedModuleGroups_WhenGroupTimesOut()
    {
        // Each timed-out group should be tracked in SkippedModuleGroups.
        // This allows users to understand which modules weren't analyzed.
        var mockAi = new Mock<IAnalysisAiService>();
        mockAi.SetupSequence(a => a.AnalyzeOneShot(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<int>(), It.IsAny<int>()))
            .ThrowsAsync(new OperationCanceledException()) // group 1
            .ThrowsAsync(new OperationCanceledException()) // group 2
            .ReturnsAsync(BuildSuccessGroupJson())
            .ReturnsAsync(BuildSuccessGroupJson())
            .ReturnsAsync(BuildSummaryJson());

        var svc    = new ProjectAnalyzerService(mockAi.Object);
        var report = await svc.AnalyzeAsync(_projectDir);

        report.SkippedModuleGroups.Should().HaveCount(2);
    }

    [Fact]
    public async Task AnalyzeAsync_PropagatesUserCancellation()
    {
        // User cancellation (via CancellationToken) should propagate immediately.
        // Don't suppress it or mark as partial — respect the user's intent to stop.
        using var cts = new CancellationTokenSource();

        var mockAi = new Mock<IAnalysisAiService>();
        mockAi.Setup(a => a.AnalyzeOneShot(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns<string, string, CancellationToken, int, int>((_, _, ct, _, _) =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            });

        var svc = new ProjectAnalyzerService(mockAi.Object);

        await svc.Invoking(s => s.AnalyzeAsync(_projectDir, ct: cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task AnalyzeAsync_AddsWarning_WhenAllGroupsTimeout()
    {
        // If ALL groups timeout (no data collected), add a suggestion to the report
        // indicating the analysis was unsuccessful and the user should retry.
        var mockAi = new Mock<IAnalysisAiService>();
        // All 4 group calls + summary call time out.
        mockAi.Setup(a => a.AnalyzeOneShot(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<int>(), It.IsAny<int>()))
            .ThrowsAsync(new OperationCanceledException());

        var svc    = new ProjectAnalyzerService(mockAi.Object);
        var report = await svc.AnalyzeAsync(_projectDir);

        report.OverallSuggestions.Should()
            .Contain(s => s.Contains("timed out"));
    }

    [Fact]
    public async Task AnalyzeAsync_ReportsProgress()
    {
        // AnalyzeAsync should report progress via IProgress<(message, percent)>.
        // This allows the CLI to show the user what's happening and estimated completion.
        var mockAi = new Mock<IAnalysisAiService>();
        SetupMockSuccess(mockAi);

        var svc             = new ProjectAnalyzerService(mockAi.Object);
        // Use ConcurrentBag to avoid thread-safety issues if progress updates arrive concurrently.
        // Enables lock-free collection of progress updates across all test threads.
        var progressUpdates = new System.Collections.Concurrent.ConcurrentBag<(string message, int percent)>();
        var progress = new Progress<(string message, int percent)>(u => progressUpdates.Add(u));

        await svc.AnalyzeAsync(_projectDir, progress);

        progressUpdates.Should().NotBeEmpty();
        // Access by named field (.percent) rather than positional .Item2 — clearer intent and safer refactoring.
        progressUpdates.Should().Contain(u => u.percent == 100);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Setup mock to return consistent success responses for all AI calls.
    // This simplifies tests that only care about the happy path.
    private static void SetupMockSuccess(Mock<IAnalysisAiService> mockAi)
    {
        mockAi.Setup(a => a.AnalyzeOneShot(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(BuildSuccessGroupJson());
    }

    // Factory: builds a JSON response with one checked item (used for mocking).
    private static string BuildSuccessGroupJson() =>
        "{\"checkedIds\":[\"M1.1.1\"],\"moduleAnalyses\":[]}";

    // Factory: builds a summary JSON response with overall pro/con/suggestion feedback.
    private static string BuildSummaryJson() =>
        "{\"overallPros\":[\"Good coverage\"],\"overallCons\":[],\"overallSuggestions\":[]}";

    // Factory: builds a complete group analysis JSON with checked IDs and per-module feedback.
    private static string BuildGroupJson(
        string[] checkedIds,
        string[]? pros = null,
        string[]? cons = null,
        string moduleNumber = "一")
    {
        var idsJson = "[" + string.Join(",", checkedIds.Select(id => $"\"{id}\"")) + "]";
        var prosJson = pros == null ? "[]" : "[" + string.Join(",", pros.Select(p => $"\"{p}\"")) + "]";
        var consJson = cons == null ? "[]" : "[" + string.Join(",", cons.Select(c => $"\"{c}\"")) + "]";

        return $"{{\"checkedIds\":{idsJson},\"moduleAnalyses\":[" +
               $"{{\"moduleNumber\":\"{moduleNumber}\",\"moduleName\":\"Test\"," +
               $"\"pros\":{prosJson},\"cons\":{consJson}," +
               $"\"suggestions\":[],\"goodPractices\":[]}}]}}";
    }

    // Factory: builds a list of SddModule objects with specified item IDs.
    // Used for testing ParseAnalysisResponse (which needs module context).
    private static List<SddModule> BuildModules(string moduleNumber, string[] itemIds)
    {
        var module = new SddModule { Number = moduleNumber, Name = "Test Module" };
        var sub    = new SddSubsection { Number = "1.1", Name = "Sub" };
        foreach (var id in itemIds)
            sub.Items.Add(new SddChecklistItem { Id = id, Description = $"Requirement {id}" });
        module.Subsections.Add(sub);
        return new List<SddModule> { module };
    }
}
