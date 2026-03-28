using FluentAssertions;
using SddChecklist.Core.Models;
using Xunit;

namespace SddChecklist.Tests.Models;

public class SddChecklistItemTests
{
    // ── Default values ────────────────────────────────────────────────────────

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Verify zero-initialized state to ensure the model can be safely constructed
        // without arguments (important for deserialization and object pools).
        var item = new SddChecklistItem();

        item.Id.Should().BeEmpty();
        item.Description.Should().BeEmpty();
        item.IsChecked.Should().BeFalse();
        item.Evidence.Should().BeNull();
        item.Notes.Should().BeNull();
    }

    // ── Property set/get ──────────────────────────────────────────────────────

    [Fact]
    public void Id_CanBeSetAndRead()
    {
        // Validate that the public Id property supports full round-trip (write → read).
        var item = new SddChecklistItem { Id = "M1.1.1" };
        item.Id.Should().Be("M1.1.1");
    }

    [Fact]
    public void Description_CanBeSetAndRead()
    {
        // Test that SDD-style descriptions (e.g., "WHEN...THEN...") are preserved without mutation.
        var item = new SddChecklistItem { Description = "The system shall validate input" };
        item.Description.Should().Be("The system shall validate input");
    }

    [Fact]
    public void IsChecked_CanBeSetToTrue()
    {
        // Ensure the toggle flag can be set to true (checked) and persists.
        var item = new SddChecklistItem { IsChecked = true };
        item.IsChecked.Should().BeTrue();
    }

    [Fact]
    public void Evidence_CanBeSetAndRead()
    {
        // Evidence typically holds file paths and line numbers (e.g., src/api/controller.cs:42).
        // Verify string identity to catch any accidental canonicalization/normalization.
        var item = new SddChecklistItem { Evidence = "src/api/controller.cs:42" };
        item.Evidence.Should().Be("src/api/controller.cs:42");
    }

    [Fact]
    public void Notes_CanBeSetAndRead()
    {
        // Notes store human-readable metadata (review comments, exceptions, etc.).
        // Verify preservation of whitespace and punctuation.
        var item = new SddChecklistItem { Notes = "Reviewed and confirmed" };
        item.Notes.Should().Be("Reviewed and confirmed");
    }

    [Fact]
    public void AllProperties_CanBeSetViaObjectInitialiser()
    {
        // Object initializers are the primary construction pattern in this codebase.
        // This test ensures all 5 properties work together without interference.
        var item = new SddChecklistItem
        {
            Id          = "M2.3.4",
            Description = "WHEN user logs in THEN system shall issue JWT",
            IsChecked   = true,
            Evidence    = "src/auth/JwtService.cs",
            Notes       = "Verified in integration test"
        };

        item.Id.Should().Be("M2.3.4");
        item.Description.Should().Be("WHEN user logs in THEN system shall issue JWT");
        item.IsChecked.Should().BeTrue();
        item.Evidence.Should().Be("src/auth/JwtService.cs");
        item.Notes.Should().Be("Verified in integration test");
    }
}
