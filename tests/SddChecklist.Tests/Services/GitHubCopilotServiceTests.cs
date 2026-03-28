using FluentAssertions;
using SddChecklist.Core.Models;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

/// <summary>
/// Tests that target only the static/pure logic in GitHubCopilotService.
/// The async methods that actually call the GitHub Models API are not tested here —
/// they require a live network and valid token, which is out of scope for unit tests.
/// </summary>
public class GitHubCopilotServiceTests
{
    // ── StripMarkdownCodeFence ────────────────────────────────────────────────

    [Fact]
    public void StripMarkdownCodeFence_ReturnsAsIs_WhenNoFence()
    {
        // If the input has no markdown code fence (``` ... ```), return it unchanged.
        // This handles JSON or other content that is already raw.
        var input = "{\"key\": \"value\"}";
        GitHubCopilotService.StripMarkdownCodeFence(input).Should().Be(input);
    }

    [Fact]
    public void StripMarkdownCodeFence_StripsPlainTripleBacktickFence()
    {
        // Standard markdown code fence without language label (``` ... ```)
        // should be stripped to reveal the inner content.
        var input = "```\n{\"key\": \"value\"}\n```";
        GitHubCopilotService.StripMarkdownCodeFence(input)
            .Should().Be("{\"key\": \"value\"}");
    }

    [Fact]
    public void StripMarkdownCodeFence_StripsJsonLabelledFence()
    {
        // Code fences with language labels (```json, ```python, etc.) are common in AI responses.
        // Strip both the fence and the label.
        var input = "```json\n[\"M1.1.1\", \"M1.1.2\"]\n```";
        GitHubCopilotService.StripMarkdownCodeFence(input)
            .Should().Be("[\"M1.1.1\", \"M1.1.2\"]");
    }

    [Fact]
    public void StripMarkdownCodeFence_TrimsLeadingAndTrailingWhitespace()
    {
        // After stripping fences, trim all leading/trailing whitespace (spaces, newlines).
        // This is important for JSON parsing (no extra newlines).
        var input = "  \n  hello  \n  ";
        GitHubCopilotService.StripMarkdownCodeFence(input).Should().Be("hello");
    }

    [Fact]
    public void StripMarkdownCodeFence_HandlesEmptyString()
    {
        // Edge case: empty input should return empty string, not null or throw.
        GitHubCopilotService.StripMarkdownCodeFence(string.Empty).Should().BeEmpty();
    }

    [Fact]
    public void StripMarkdownCodeFence_HandlesWhitespaceOnlyString()
    {
        // Input with only whitespace should be trimmed to empty.
        GitHubCopilotService.StripMarkdownCodeFence("   \n   ").Should().BeEmpty();
    }

    [Fact]
    public void StripMarkdownCodeFence_PreservesMultiLineContent()
    {
        // Multi-line content inside fences should be preserved (all line breaks intact).
        var inner = "line1\nline2\nline3";
        var input = $"```\n{inner}\n```";
        GitHubCopilotService.StripMarkdownCodeFence(input).Should().Be(inner);
    }

    // ── ParseJsonArrayResponse ────────────────────────────────────────────────

    [Fact]
    public void ParseJsonArrayResponse_ParsesValidJsonArray()
    {
        // Happy path: valid JSON array of strings.
        var result = GitHubCopilotService.ParseJsonArrayResponse("[\"M1.1.1\", \"M1.1.2\", \"M2.3.1\"]");
        result.Should().BeEquivalentTo(new[] { "M1.1.1", "M1.1.2", "M2.3.1" });
    }

    [Fact]
    public void ParseJsonArrayResponse_ReturnsEmptySet_WhenNoBrackets()
    {
        // If the input doesn't contain JSON array brackets, return empty set.
        // Don't try to parse or throw — graceful degradation.
        GitHubCopilotService.ParseJsonArrayResponse("no array here").Should().BeEmpty();
    }

    [Fact]
    public void ParseJsonArrayResponse_FallsBackToRegex_WhenJsonMalformed()
    {
        // When JSON is syntactically invalid, fall back to regex extraction.
        // This handles AI responses that contain M-IDs but not valid JSON
        // (e.g., "I think M1.1.1 and M2.2.2 are implemented").
        var result = GitHubCopilotService.ParseJsonArrayResponse("[M1.1.1, M2.2.2]");
        result.Should().Contain("M1.1.1").And.Contain("M2.2.2");
    }

    [Fact]
    public void ParseJsonArrayResponse_StripsCodeFenceBeforeParsing()
    {
        // AI responses often include code fences. Strip them first, then parse.
        var input = "```json\n[\"M3.1.1\"]\n```";
        var result = GitHubCopilotService.ParseJsonArrayResponse(input);
        result.Should().Contain("M3.1.1");
    }

    [Fact]
    public void ParseJsonArrayResponse_ReturnsHashSet_NoDuplicates()
    {
        // Use HashSet internally to automatically remove duplicates.
        // If the AI lists "M1.1.1" twice, we should count it only once.
        var result = GitHubCopilotService.ParseJsonArrayResponse("[\"M1.1.1\", \"M1.1.1\"]");
        result.Should().HaveCount(1);
    }

    // ── CloneDocument ─────────────────────────────────────────────────────────

    [Fact]
    public void CloneDocument_CreatesIndependentCopy()
    {
        // Deep copy: mutating the clone must not affect the source.
        // This is critical for running hypothetical "what if" analyses without
        // corrupting the original document state.
        var source = BuildDoc();
        var clone  = GitHubCopilotService.CloneDocument(source);

        // Mutating the clone must not affect the source.
        clone.Modules[0].Subsections[0].Items[0].IsChecked = true;
        source.Modules[0].Subsections[0].Items[0].IsChecked.Should().BeFalse();
    }

    [Fact]
    public void CloneDocument_PreservesAllProperties()
    {
        // All top-level document properties must be copied.
        var source = new SddDocument
        {
            ProjectName = "Foo",
            Description = "Bar",
            Version     = "2.0.0",
            GeneratedBy = "Test"
        };
        var clone = GitHubCopilotService.CloneDocument(source);

        clone.ProjectName.Should().Be("Foo");
        clone.Description.Should().Be("Bar");
        clone.Version.Should().Be("2.0.0");
        clone.GeneratedBy.Should().Be("Test");
    }

    [Fact]
    public void CloneDocument_PreservesModuleStructure()
    {
        // Deep copy must include all modules and nested subsections/items.
        var source = BuildDoc();
        var clone  = GitHubCopilotService.CloneDocument(source);

        clone.Modules.Should().HaveCount(1);
        clone.Modules[0].Subsections[0].Items.Should().HaveCount(2);
    }

    [Fact]
    public void CloneDocument_PreservesItemIds()
    {
        // Item IDs (e.g., "M1.1.1") must be preserved exactly during cloning.
        var source = BuildDoc();
        var clone  = GitHubCopilotService.CloneDocument(source);

        clone.Modules[0].Subsections[0].Items[0].Id.Should().Be("M1.1.1");
        clone.Modules[0].Subsections[0].Items[1].Id.Should().Be("M1.1.2");
    }

    // ── AnalyzeOneShot argument validation ────────────────────────────────────

    [Fact]
    public async Task AnalyzeOneShot_ThrowsArgumentOutOfRange_ForZeroTimeout()
    {
        // timeoutSeconds must be > 0 (zero is invalid).
        var svc = new GitHubCopilotService("fake-token");
        await svc.Invoking(s => s.AnalyzeOneShot("sys", "user", timeoutSeconds: 0))
            .Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithMessage("*timeoutSeconds*");
    }

    [Fact]
    public async Task AnalyzeOneShot_ThrowsArgumentOutOfRange_ForNegativeTimeout()
    {
        // timeoutSeconds must be positive.
        var svc = new GitHubCopilotService("fake-token");
        await svc.Invoking(s => s.AnalyzeOneShot("sys", "user", timeoutSeconds: -1))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task AnalyzeOneShot_ThrowsArgumentOutOfRange_For301Timeout()
    {
        // timeoutSeconds must be <= 300 (upper boundary).
        // 5 minutes is the practical limit for API calls (prevent hanging indefinitely).
        var svc = new GitHubCopilotService("fake-token");
        await svc.Invoking(s => s.AnalyzeOneShot("sys", "user", timeoutSeconds: 301))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // Boundary tests: 1 and 300 are valid — they should NOT throw before reaching
    // the API call (the test will fail with a network error, not ArgumentOutOfRangeException).
    [Theory]
    [InlineData(1)]
    [InlineData(300)]
    public async Task AnalyzeOneShot_DoesNotThrowArgumentOutOfRange_ForBoundaryValues(int timeout)
    {
        // At the boundary values (1 second and 300 seconds), validation should pass.
        // The method may fail due to network/auth issues, but not parameter validation.
        var svc = new GitHubCopilotService("fake-token");
        var ex  = await Record.ExceptionAsync(
            () => svc.AnalyzeOneShot("sys", "user", timeoutSeconds: timeout));

        // The only acceptable exceptions at boundary values are network/auth errors,
        // NOT ArgumentOutOfRangeException.
        ex.Should().NotBeOfType<ArgumentOutOfRangeException>();
    }

    // ── Conversation management ───────────────────────────────────────────────

    [Fact]
    public void ResetConversation_DoesNotThrow()
    {
        // ResetConversation should always succeed, clearing any prior messages.
        // This allows reusing the service instance for independent analyses.
        var svc = new GitHubCopilotService("fake-token");
        svc.AddSystemMessage("hello");
        var act = () => svc.ResetConversation();
        act.Should().NotThrow();
    }

    [Fact]
    public void AddSystemMessage_DoesNotThrow()
    {
        // Adding a system message should always succeed (synchronous operation).
        var svc = new GitHubCopilotService("fake-token");
        var act = () => svc.AddSystemMessage("You are a helpful assistant.");
        act.Should().NotThrow();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Factory to build a minimal document for clone testing.
    private static SddDocument BuildDoc()
    {
        var doc  = new SddDocument { ProjectName = "Test" };
        var mod  = new SddModule { Number = "一", Name = "CRUD" };
        var sub  = new SddSubsection { Number = "1.1", Name = "Basic" };
        sub.Items.Add(new SddChecklistItem { Id = "M1.1.1", IsChecked = false });
        sub.Items.Add(new SddChecklistItem { Id = "M1.1.2", IsChecked = false });
        mod.Subsections.Add(sub);
        doc.Modules.Add(mod);
        return doc;
    }
}
