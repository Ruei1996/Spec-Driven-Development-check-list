using FluentAssertions;
using SddChecklist.Core.Models;
using Xunit;

namespace SddChecklist.Tests.Models;

public class SddModuleTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    // Factory helper to reduce boilerplate in test cases. Each tuple (isChecked, count)
    // represents one subsection with N items all having the same checked state.
    private static SddModule BuildModule(params (bool isChecked, int count)[] subsectionSpecs)
    {
        var module = new SddModule { Number = "一", Name = "Test Module" };
        int subsIndex = 1;
        foreach (var (isChecked, count) in subsectionSpecs)
        {
            var sub = new SddSubsection { Number = $"1.{subsIndex++}", Name = "Sub" };
            for (int i = 0; i < count; i++)
                sub.Items.Add(new SddChecklistItem { Id = $"M1.{subsIndex}.{i + 1}", IsChecked = isChecked });
            module.Subsections.Add(sub);
        }
        return module;
    }

    // ── Default values ────────────────────────────────────────────────────────

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Verify that a new, unconstructed module has zero items and zero counts.
        // This is critical for lazy initialization and avoiding null-ref errors.
        var module = new SddModule();
        module.Number.Should().BeEmpty();
        module.Name.Should().BeEmpty();
        module.Subsections.Should().BeEmpty();
        module.TotalItems.Should().Be(0);
        module.CheckedItems.Should().Be(0);
    }

    // ── TotalItems ────────────────────────────────────────────────────────────

    [Fact]
    public void TotalItems_ReturnsZeroForEmptyModule()
    {
        // Edge case: empty module must report 0 items, not null or error.
        var module = new SddModule();
        module.TotalItems.Should().Be(0);
    }

    [Fact]
    public void TotalItems_SumsAcrossAllSubsections()
    {
        // Functional test: TotalItems aggregates counts from multiple subsections (3 + 2 = 5).
        // Ensures the calculation doesn't stop at the first subsection.
        var module = BuildModule((false, 3), (false, 2));
        module.TotalItems.Should().Be(5);
    }

    [Fact]
    public void TotalItems_IsCachedAfterFirstAccess()
    {
        // This test validates that TotalItems uses caching for performance:
        // prime the cache by accessing it, then mutate the module without invalidation,
        // and verify the cached value is returned (not recomputed).
        var module = BuildModule((false, 3));
        _ = module.TotalItems;               // prime the cache
        module.Subsections[0].Items.Add(new SddChecklistItem()); // mutate without invalidate
        // Cache returns the pre-mutation value (3), proving caching is active.
        module.TotalItems.Should().Be(3);
    }

    // ── CheckedItems ──────────────────────────────────────────────────────────

    [Fact]
    public void CheckedItems_ReturnsZeroWhenNoneChecked()
    {
        // When all items are unchecked, CheckedItems must be exactly 0.
        var module = BuildModule((false, 4));
        module.CheckedItems.Should().Be(0);
    }

    [Fact]
    public void CheckedItems_CountsOnlyCheckedItems()
    {
        // Only items with IsChecked=true should be counted; test across multiple subsections.
        // subsection 1: 2 checked, subsection 2: 1 unchecked → total should be 2.
        var module = BuildModule((true, 2), (false, 1));
        module.CheckedItems.Should().Be(2);
    }

    [Fact]
    public void CheckedItems_IsCachedAfterFirstAccess()
    {
        // Similar to TotalItems caching: verify that CheckedItems also uses a cache
        // and does not recompute after items are added without explicit invalidation.
        var module = BuildModule((true, 2));
        _ = module.CheckedItems;
        // Add a checked item without invalidating — cache should still return 2.
        module.Subsections[0].Items.Add(new SddChecklistItem { IsChecked = true });
        module.CheckedItems.Should().Be(2);
    }

    // ── AllItems ──────────────────────────────────────────────────────────────

    [Fact]
    public void AllItems_ReturnsFlatEnumerableAcrossSubsections()
    {
        // AllItems should flatten the nested structure (subsections → items) into a single sequence.
        // Test with 2 subsections: 2 + 3 items = 5 total.
        var module = BuildModule((false, 2), (true, 3));
        module.AllItems.Should().HaveCount(5);
    }

    [Fact]
    public void AllItems_ReturnsEmptyForModuleWithNoSubsections()
    {
        // Edge case: a module with no subsections should return an empty enumerable,
        // not null or throw.
        var module = new SddModule();
        module.AllItems.Should().BeEmpty();
    }

    // ── InvalidateCountCache ──────────────────────────────────────────────────

    [Fact]
    public void InvalidateCountCache_ForcesRecomputationOfTotalItems()
    {
        // After accessing TotalItems (priming cache → 2), manually add an item and
        // call InvalidateCountCache(). The next access to TotalItems should return
        // the recomputed value (3), proving the cache was flushed.
        var module = BuildModule((false, 2));
        _ = module.TotalItems;                                    // prime cache → 2
        module.Subsections[0].Items.Add(new SddChecklistItem()); // mutate
        module.InvalidateCountCache();                            // bust cache
        module.TotalItems.Should().Be(3);                        // recomputed
    }

    [Fact]
    public void InvalidateCountCache_ForcesRecomputationOfCheckedItems()
    {
        // Similar to TotalItems: invalidate should force CheckedItems to recompute.
        // Start with 0 checked, manually set one to true, invalidate, and verify recomputation.
        var module = BuildModule((false, 2));
        _ = module.CheckedItems;                                     // prime cache → 0
        module.Subsections[0].Items[0].IsChecked = true;             // mutate
        module.InvalidateCountCache();                               // bust cache
        module.CheckedItems.Should().Be(1);                         // recomputed
    }

    [Fact]
    public void InvalidateCountCache_CanBeCalledOnEmptyModule()
    {
        // InvalidateCountCache should be idempotent and safe to call on empty modules
        // (no subsections, no items).
        var module = new SddModule();
        module.InvalidateCountCache(); // should not throw
        module.TotalItems.Should().Be(0);
    }
}
